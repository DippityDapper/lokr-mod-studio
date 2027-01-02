"""The mod server maker (tools/mod-catalog.py): a folder of approved mod zips made into catalog.json, mods/ and
pictures/ (every field as docs/modding/mod-servers.md says, addresses relative to the catalog, size and SHA-256 of the
zip served, C# marked, needs and gameApi from mod.json, the picture inside the zip or beside it, the description from
mod.json or beside it); zips refused for entries escaping the mod's folder (.., absolute, drive, backslash, link, two
top folders), for what Share this mod leaves out, for a missing or wrong mod.json, a bad picture or a second zip of the
same mod; nothing written while one is refused unless --keep-going; files the catalog no longer names taken out; tags
worked out from the zip as the game works them out (the shared table of cases), the maker's chosen tags, mature from
mod.json or the server's list with its picture in maturePicture only, and "added" kept across runs; earlier versions
(APPROVED/earlier/) listed and served, revoked versions (APPROVED/revoked.json) listed and never served, the newest
good version offered in place of a revoked one; signing (--make-key, --sign, --verify) checked here and by openssl,
tampered catalogs and keys inside the served or approved folders refused, and the game's signed fixture site checked.

Usage: python3 -m unittest discover -s tools/tests (tools/proof.sh runs it first)
"""
import base64
import hashlib
import importlib.util
import io
import json
import os
import shutil
import stat
import struct
import subprocess
import tempfile
import unittest
import zipfile
import zlib

HERE = os.path.dirname(os.path.abspath(__file__))
SPEC = importlib.util.spec_from_file_location("mod_catalog", os.path.join(os.path.dirname(HERE), "mod-catalog.py"))
CATALOG = importlib.util.module_from_spec(SPEC)
SPEC.loader.exec_module(CATALOG)


def png(width=4, height=4):
    """A small PNG of one colour."""
    def chunk(kind, data):
        return struct.pack(">I", len(data)) + kind + data + struct.pack(">I", zlib.crc32(kind + data) & 0xFFFFFFFF)
    rows = b"".join(b"\x00" + b"\x40\x80\xc0" * width for _ in range(height))
    return b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", width, height, 8, 2, 0, 0, 0)) + chunk(b"IDAT", zlib.compress(rows)) + chunk(b"IEND", b"")


def manifest(mod_id, version="1.0.0", **extra):
    """A mod.json's text."""
    made = {"id": mod_id, "name": mod_id.title(), "version": version, "author": "Tester", "gameApi": "3.26"}
    made.update(extra)
    return json.dumps(made)


class ModCatalogTests(unittest.TestCase):
    def setUp(self):
        self.temp = tempfile.TemporaryDirectory()
        self.approved = os.path.join(self.temp.name, "approved")
        self.out = os.path.join(self.temp.name, "site")
        os.makedirs(self.approved)
        self.said = []

    def tearDown(self):
        self.temp.cleanup()

    def zip(self, name, files, links=()):
        """A zip in the approved folder holding files (name: text or bytes) and links (name: target)."""
        path = os.path.join(self.approved, name)
        with zipfile.ZipFile(path, "w", zipfile.ZIP_DEFLATED) as archive:
            for entry, data in files.items():
                archive.writestr(entry, data)
            for entry, target in links:
                info = zipfile.ZipInfo(entry)
                info.create_system = 3
                info.external_attr = (0o120777 << 16)
                archive.writestr(info, target)
        return path

    def make(self, **options):
        return CATALOG.make(self.approved, self.out, say=self.said.append, **options)

    def test_a_folder_of_zips_makes_the_catalog_and_its_files(self):
        heroes = self.zip("proto-heroes-1.2.0.zip", {
            "proto-heroes/mod.json": manifest("proto-heroes", "1.2.0", name="Proto Heroes", description="Three heroes,\n eight abilities each.",
                                              dependencies=["base-pack", {"id": "sounds", "version": ">=1.0 <2"}]),
            "proto-heroes/picture.png": png(8, 6),
            "proto-heroes/scripts/Hello.cs": "class Hello {}",
            "proto-heroes/README-proto-heroes.txt": "made with Mod Studio",
        })
        self.zip("base-pack.zip", {"base-pack/mod.json": manifest("base-pack", "0.3", gameApi=None), "base-pack/strings/en.json": "{}"})
        with open(os.path.join(self.approved, "base-pack.png"), "wb") as f:
            f.write(png(2, 2))
        with open(os.path.join(self.approved, "base-pack.txt"), "w") as f:
            f.write("Shared pieces\nfor other mods.\n\nMore words nobody reads.")
        os.utime(heroes, (1767096000, 1767096000))
        with open(os.path.join(self.approved, "server.json"), "w") as f:
            json.dump({"name": "Test  Server", "description": "Mods checked by hand."}, f)
        catalog, refused = self.make()
        self.assertEqual([], refused)
        with open(os.path.join(self.out, "catalog.json")) as f:
            self.assertEqual(catalog, json.load(f))
        self.assertEqual(1, catalog["format"])
        self.assertEqual("Test Server", catalog["name"])
        self.assertEqual("Mods checked by hand.", catalog["description"])
        self.assertEqual(["base-pack", "proto-heroes"], [m["id"] for m in catalog["mods"]])
        base, hero = catalog["mods"]
        self.assertEqual(["id", "name", "author", "version", "description", "picture", "download", "size", "sha256", "needs", "gameApi", "csharp", "tags", "added", "updated"], list(hero))
        self.assertEqual(["csharp"], hero["tags"])
        self.assertEqual([], base["tags"])
        self.assertEqual("Proto Heroes", hero["name"])
        self.assertEqual("Tester", hero["author"])
        self.assertEqual("1.2.0", hero["version"])
        self.assertEqual("Three heroes, eight abilities each.", hero["description"])
        self.assertEqual("mods/proto-heroes-1.2.0.zip", hero["download"])
        self.assertEqual("pictures/proto-heroes-1.2.0.png", hero["picture"])
        self.assertEqual([{"id": "base-pack"}, {"id": "sounds", "version": ">=1.0 <2"}], hero["needs"])
        self.assertEqual("3.26", hero["gameApi"])
        self.assertTrue(hero["csharp"])
        self.assertEqual("2025-12-30T12:00:00Z", hero["updated"])
        with open(heroes, "rb") as f:
            data = f.read()
        self.assertEqual(len(data), hero["size"])
        self.assertEqual(hashlib.sha256(data).hexdigest(), hero["sha256"])
        with open(os.path.join(self.out, hero["download"]), "rb") as f:
            self.assertEqual(data, f.read())
        with open(os.path.join(self.out, hero["picture"]), "rb") as f:
            self.assertEqual(png(8, 6), f.read())
        self.assertFalse(base["csharp"])
        self.assertNotIn("gameApi", base)
        self.assertEqual("Base-Pack", base["name"])
        self.assertEqual("Shared pieces for other mods.", base["description"])
        self.assertEqual("pictures/base-pack-0.3.png", base["picture"])
        self.assertEqual("mods/base-pack-0.3.zip", base["download"])
        self.assertEqual(hero["updated"] if hero["updated"] > base["updated"] else base["updated"], catalog["updated"])
        self.assertEqual(["catalog.json", "mods", "pictures"], sorted(os.listdir(self.out)))
        self.assertTrue(any(line.startswith("CATALOG ") and "2 mods" in line for line in self.said))

    def test_entries_escaping_the_mods_folder_are_refused(self):
        cases = {
            "dots.zip": ({"dots/mod.json": manifest("dots"), "dots/../evil.txt": "x"}, ()),
            "absolute.zip": ({"absolute/mod.json": manifest("absolute"), "/etc/evil.txt": "x"}, ()),
            "drive.zip": ({"drive/mod.json": manifest("drive"), "drive/C:/evil.txt": "x"}, ()),
            "backslash.zip": ({"backslash/mod.json": manifest("backslash"), "backslash\\..\\evil.txt": "x"}, ()),
            "link.zip": ({"link/mod.json": manifest("link")}, (("link/home", "/home"),)),
            "two.zip": ({"two/mod.json": manifest("two"), "other/evil.txt": "x"}, ()),
            "loose.zip": ({"loose.txt": "x"}, ()),
            "reserved.zip": ({"reserved/mod.json": manifest("reserved"), "reserved/aux.json": "{}"}, ()),
            "twins.zip": ({"twins/mod.json": manifest("twins"), "twins/A.json": "{}", "twins/a.json": "{}"}, ()),
        }
        for name, (files, links) in cases.items():
            self.zip(name, files, links)
        catalog, refused = self.make()
        self.assertIsNone(catalog)
        self.assertEqual(sorted(cases), sorted(z for z, _ in refused))
        reasons = dict(refused)
        self.assertIn("has an empty, . or .. part", reasons["dots.zip"])
        self.assertIn("absolute path", reasons["absolute.zip"])
        self.assertIn("drive", reasons["drive.zip"])
        self.assertIn("backslash", reasons["backslash.zip"])
        self.assertIn("is a link", reasons["link.zip"])
        self.assertIn("more than one folder", reasons["two.zip"])
        self.assertIn("outside the mod's folder", reasons["loose.zip"])
        self.assertIn("Windows reserves", reasons["reserved.zip"])
        self.assertIn("same file on Windows", reasons["twins.zip"])
        self.assertFalse(os.path.exists(self.out))
        self.assertTrue(any(line.startswith("NOTHING WRITTEN") for line in self.said))

    def test_what_share_leaves_out_is_refused(self):
        for name, entry in [("source", "source/art.kra"), ("kit", "kit/tool/package.json"), ("bin", "scripts/bin/Mod.dll"),
                            ("hidden", ".git/config"), ("project", "scripts/Mod.csproj"), ("litter", "Thumbs.db"),
                            ("backup", "units/hero.json~"), ("nested", "extra.zip"), ("pkgsource", "packages/heroes/source/a.png")]:
            self.zip(name + ".zip", {name + "/mod.json": manifest(name), name + "/" + entry: "x"})
        catalog, refused = self.make()
        self.assertIsNone(catalog)
        self.assertEqual(9, len(refused))
        self.assertTrue(all("which Share this mod leaves out" in reason for _, reason in refused), refused)
        self.assertFalse(CATALOG.left_out("packages/heroes/units/hero.json"))
        self.assertFalse(CATALOG.left_out("scripts/Hello.cs"))
        self.assertFalse(CATALOG.left_out("README-proto.txt"))

    def test_a_missing_or_wrong_mod_json_is_refused(self):
        self.zip("none.zip", {"none/units/a.json": "{}"})
        self.zip("broken.zip", {"broken/mod.json": "{ not json"})
        self.zip("other.zip", {"other/mod.json": manifest("someone-else")})
        self.zip("noversion.zip", {"noversion/mod.json": json.dumps({"id": "noversion"})})
        self.zip("badrange.zip", {"badrange/mod.json": manifest("badrange", dependencies=[{"id": "a", "version": "soon"}])})
        self.zip("badid.zip", {"-bad/mod.json": manifest("-bad")})
        catalog, refused = self.make()
        reasons = dict(refused)
        self.assertIn("has no none/mod.json", reasons["none.zip"])
        self.assertIn("can't be read", reasons["broken.zip"])
        self.assertIn("isn't its folder's name", reasons["other.zip"])
        self.assertIn("isn't a version", reasons["noversion.zip"])
        self.assertIn("isn't a range", reasons["badrange.zip"])
        self.assertIn("isn't a mod id", reasons["badid.zip"])

    def test_bad_pictures_and_twin_mods_are_refused(self):
        self.zip("big.zip", {"big/mod.json": manifest("big"), "big/picture.png": png(2000, 10)})
        self.zip("fake.zip", {"fake/mod.json": manifest("fake"), "fake/picture.png": b"GIF89a not a png"})
        self.zip("twin-a.zip", {"twin/mod.json": manifest("twin", "1.0.0")})
        self.zip("twin-b.zip", {"twin/mod.json": manifest("twin", "1.1.0")})
        catalog, refused = self.make()
        reasons = dict(refused)
        self.assertIn("2000x10", reasons["big.zip"])
        self.assertIn("isn't a PNG or JPEG", reasons["fake.zip"])
        self.assertIn("twin-a.zip also holds the mod twin", reasons["twin-b.zip"])
        self.assertEqual((10, 20, "jpg"), CATALOG.picture_size(b"\xff\xd8\xff\xe0\x00\x04ab\xff\xc0\x00\x11\x08\x00\x14\x00\x0a\x03"))

    def test_keep_going_leaves_the_refused_out_and_later_runs_take_old_files_away(self):
        self.zip("good.zip", {"good/mod.json": manifest("good", "1.0.0"), "good/picture.png": png()})
        bad = self.zip("bad.zip", {"bad/mod.json": manifest("bad"), "bad/../x": "x"})
        catalog, refused = self.make(keep_going=True)
        self.assertEqual(["good"], [m["id"] for m in catalog["mods"]])
        self.assertEqual(["bad.zip"], [z for z, _ in refused])
        os.remove(bad)
        os.remove(os.path.join(self.approved, "good.zip"))
        self.zip("good.zip", {"good/mod.json": manifest("good", "1.1.0")})
        catalog, refused = self.make()
        self.assertEqual([], refused)
        self.assertEqual("mods/good-1.1.0.zip", catalog["mods"][0]["download"])
        self.assertNotIn("picture", catalog["mods"][0])
        self.assertEqual(["good-1.1.0.zip"], os.listdir(os.path.join(self.out, "mods")))
        self.assertEqual([], os.listdir(os.path.join(self.out, "pictures")))
        self.assertFalse([n for n in os.listdir(self.out) if n.endswith(".writing")])

    def test_names_versions_and_folders(self):
        self.assertEqual("hero-1.0.0-beta_2.zip", CATALOG.file_name("hero", "1.0.0-beta 2"))
        self.assertEqual("hero.zip", CATALOG.file_name("hero", ""))
        self.assertEqual([1, 2, 0], CATALOG.parse_version("1.2.0-rc1+build"))
        self.assertIsNone(CATALOG.parse_version("1..2"))
        self.assertIsNone(CATALOG.parse_version("v1"))
        self.assertTrue(CATALOG.is_range(">=1.2, <2"))
        self.assertTrue(CATALOG.is_range("*"))
        self.assertFalse(CATALOG.is_range(">=one"))
        with self.assertRaises(SystemExit):
            CATALOG.make(self.approved, os.path.join(self.approved, "site"), say=self.said.append)
        os.makedirs(os.path.join(self.out, "mods"))
        with self.assertRaises(SystemExit):
            CATALOG.make(os.path.join(self.out, "mods"), self.out, say=self.said.append)


class ModTagTests(unittest.TestCase):
    def setUp(self):
        self.temp = tempfile.TemporaryDirectory()
        self.approved = os.path.join(self.temp.name, "approved")
        self.out = os.path.join(self.temp.name, "site")
        os.makedirs(self.approved)

    def tearDown(self):
        self.temp.cleanup()

    def zip(self, name, files):
        with zipfile.ZipFile(os.path.join(self.approved, name), "w") as archive:
            for entry, data in files.items():
                archive.writestr(entry, data)

    def test_tags_are_worked_out_as_the_game_works_them_out(self):
        with open(os.path.join(os.path.dirname(os.path.dirname(HERE)), "ExportedProject", "TestFixtures", "ModTags", "cases.json"), encoding="utf-8") as f:
            cases = json.load(f)["cases"]
        self.assertGreater(len(cases), 20)
        for case in cases:
            self.assertEqual(case["tags"], CATALOG.content_tags(case["paths"]), case["paths"])

    def test_chosen_tags_mature_and_added(self):
        self.zip("crows.zip", {
            "crows/mod.json": manifest("crows", tags=["Story", "hard", "made-up", 3], description="Crows."),
            "crows/units/Crow.json": "{}",
            "crows/abilities/peck.json": "{}",
            "crows/picture.png": png(),
        })
        self.zip("gore.zip", {"gore/mod.json": manifest("gore", mature=True), "gore/picture.png": png(), "gore/strings/de.json": "{}"})
        self.zip("swears.zip", {"swears/mod.json": manifest("swears"), "swears/picture.png": png()})
        with open(os.path.join(self.approved, "mature.txt"), "w") as f:
            f.write("# the reviewer's list\nswears\n")
        catalog, refused = CATALOG.make(self.approved, self.out, say=lambda _: None)
        self.assertEqual([], refused)
        mods = {m["id"]: m for m in catalog["mods"]}
        self.assertEqual(["characters", "abilities", "story", "hard"], mods["crows"]["tags"])
        self.assertNotIn("mature", mods["crows"])
        self.assertIn("picture", mods["crows"])
        for mature in ("gore", "swears"):
            self.assertTrue(mods[mature]["mature"], mature)
            self.assertNotIn("picture", mods[mature], "an older game must find no picture to show unblurred")
            self.assertTrue(os.path.isfile(os.path.join(self.out, mods[mature]["maturePicture"])))
        self.assertEqual(["translations"], mods["gore"]["tags"])
        first = mods["crows"]["added"]
        with open(os.path.join(self.out, "catalog.json")) as f:
            kept = json.load(f)
        for m in kept["mods"]:
            m["added"] = "2026-01-01T00:00:00Z"
        with open(os.path.join(self.out, "catalog.json"), "w") as f:
            json.dump(kept, f)
        again, _ = CATALOG.make(self.approved, self.out, say=lambda _: None)
        self.assertTrue(first.endswith("Z"))
        self.assertEqual(["2026-01-01T00:00:00Z"] * 3, [m["added"] for m in again["mods"]], "added is kept from the last catalog")
        other = os.path.join(self.temp.name, "list.txt")
        with open(other, "w") as f:
            f.write("crows\n")
        marked, _ = CATALOG.make(self.approved, self.out, say=lambda _: None, mature=other)
        self.assertTrue({m["id"]: m for m in marked["mods"]}["crows"]["mature"])
        self.assertNotIn("mature", {m["id"]: m for m in marked["mods"]}["swears"], "--mature names the list instead of mature.txt")



class EarlierAndRevokedTests(unittest.TestCase):
    def setUp(self):
        self.temp = tempfile.TemporaryDirectory()
        self.approved = os.path.join(self.temp.name, "approved")
        self.out = os.path.join(self.temp.name, "site")
        os.makedirs(os.path.join(self.approved, "earlier"))
        self.said = []

    def tearDown(self):
        self.temp.cleanup()

    def zip(self, name, mod_id, version, earlier=False, **extra):
        path = os.path.join(self.approved, "earlier" if earlier else "", name)
        with zipfile.ZipFile(path, "w") as archive:
            archive.writestr(mod_id + "/mod.json", manifest(mod_id, version, **extra))
            archive.writestr(mod_id + "/strings/en.json", json.dumps({"V": version}))
        return path

    def revoke(self, items):
        with open(os.path.join(self.approved, "revoked.json"), "w") as f:
            json.dump(items, f)

    def make(self, **options):
        return CATALOG.make(self.approved, self.out, say=self.said.append, **options)

    def test_earlier_versions_are_listed_and_served(self):
        self.zip("crow-1.3.0.zip", "crow", "1.3.0")
        self.zip("crow-1.2.0.zip", "crow", "1.2.0", earlier=True, dependencies=[{"id": "base", "version": ">=1"}])
        old = self.zip("crow-1.10.zip", "crow", "1.1.0", earlier=True)
        self.zip("gone-1.0.zip", "gone", "1.0.0", earlier=True)
        catalog, refused = self.make()
        self.assertEqual([], refused)
        crow = catalog["mods"][0]
        self.assertEqual(["crow"], [m["id"] for m in catalog["mods"]], "an earlier zip of a mod with no current one isn't served")
        self.assertEqual("1.3.0", crow["version"])
        self.assertEqual(["1.2.0", "1.1.0"], [e["version"] for e in crow["earlier"]], "newest first")
        first = crow["earlier"][0]
        self.assertEqual(["version", "download", "size", "sha256", "needs", "gameApi", "csharp", "updated"], list(first))
        self.assertEqual([{"id": "base", "version": ">=1"}], first["needs"])
        with open(old, "rb") as f:
            data = f.read()
        self.assertEqual(hashlib.sha256(data).hexdigest(), crow["earlier"][1]["sha256"])
        self.assertEqual(len(data), crow["earlier"][1]["size"])
        self.assertEqual(["crow-1.1.0.zip", "crow-1.2.0.zip", "crow-1.3.0.zip"], sorted(os.listdir(os.path.join(self.out, "mods"))))
        self.assertNotIn("revoked", catalog)
        self.assertTrue(any(line.startswith("not served earlier/gone-1.0.zip") for line in self.said), self.said)

    def test_earlier_versions_must_be_older_and_once(self):
        self.zip("crow-1.3.0.zip", "crow", "1.3.0")
        self.zip("crow-1.3.zip", "crow", "1.3", earlier=True)
        self.zip("crow-1.2.zip", "crow", "1.2", earlier=True)
        self.zip("crow-1.2.0.zip", "crow", "1.2.0", earlier=True)
        catalog, refused = self.make()
        self.assertIsNone(catalog)
        reasons = dict(refused)
        self.assertIn("isn't older than the current crow 1.3.0", reasons["earlier/crow-1.3.zip"])
        self.assertIn("twice", reasons["earlier/crow-1.2.zip"] if "earlier/crow-1.2.zip" in reasons else reasons["earlier/crow-1.2.0.zip"])

    def test_revoked_versions_are_listed_and_never_served(self):
        self.zip("crow-1.3.0.zip", "crow", "1.3.0")
        self.zip("crow-1.2.0.zip", "crow", "1.2.0", earlier=True)
        self.zip("crow-1.1.0.zip", "crow", "1.1.0", earlier=True)
        self.zip("ashen.zip", "ashen", "1.0.0")
        self.zip("ember.zip", "ember", "2.0.0")
        self.revoke([{"id": "crow", "versions": ["1.3"], "reason": "malicious", "note": "Sends\n your saves away."},
                     {"id": "ashen", "versions": "1.0.0"}, {"id": "crow", "versions": ["1.3.0", "0.9"]}])
        catalog, refused = self.make()
        self.assertEqual([], refused)
        mods = {m["id"]: m for m in catalog["mods"]}
        self.assertEqual(["crow", "ember"], sorted(mods), "a mod revoked in every version is only in revoked")
        self.assertEqual("1.2.0", mods["crow"]["version"], "the newest version that isn't revoked is offered")
        self.assertEqual("mods/crow-1.2.0.zip", mods["crow"]["download"])
        self.assertEqual(["1.1.0"], [e["version"] for e in mods["crow"]["earlier"]])
        self.assertEqual([{"id": "ashen", "versions": ["1.0.0"], "reason": "malicious"},
                          {"id": "crow", "versions": ["1.3", "0.9"], "reason": "malicious", "note": "Sends your saves away."}], catalog["revoked"])
        self.assertEqual(["crow-1.1.0.zip", "crow-1.2.0.zip", "ember-2.0.0.zip"], sorted(os.listdir(os.path.join(self.out, "mods"))), "no revoked zip is served")
        self.assertEqual(["format", "name", "description", "updated", "mods", "revoked"], list(catalog))
        self.assertTrue(CATALOG.is_revoked(catalog["revoked"], "CROW", "1.3.0"))

    def test_a_bad_revocation_list_is_refused(self):
        self.zip("crow.zip", "crow", "1.0.0")
        for items, words in [({"nope": 1}, "isn't a list"), ([{"versions": ["1.0"]}], "has no mod id"), ([{"id": "crow", "versions": ["soon"]}], "aren't versions"),
                             ([{"id": "crow", "versions": ["1.0"], "reason": "rude"}], "isn't one of malicious"), ([{"id": "crow", "versions": ["1.0"], "note": "x" * 301}], "up to 300")]:
            self.revoke(items)
            catalog, refused = self.make()
            self.assertIsNone(catalog)
            self.assertIn(words, dict(refused)["revoked.json"])


def openssl_works():
    try:
        return subprocess.run(["openssl", "version"], stdout=subprocess.PIPE, stderr=subprocess.PIPE).returncode == 0
    except FileNotFoundError:
        return False


@unittest.skipUnless(openssl_works(), "openssl isn't installed")
class SigningTests(unittest.TestCase):
    def setUp(self):
        self.temp = tempfile.TemporaryDirectory()
        self.approved = os.path.join(self.temp.name, "approved")
        self.out = os.path.join(self.temp.name, "site")
        self.key = os.path.join(self.temp.name, "keys", "catalog-key.pem")
        os.makedirs(self.approved)
        with zipfile.ZipFile(os.path.join(self.approved, "crow.zip"), "w") as archive:
            archive.writestr("crow/mod.json", manifest("crow", "1.0.0", description="Crows \u00e0 la carte."))
        self.said = []
        CATALOG.make_key(self.key, passphrase=False, say=self.said.append)

    def tearDown(self):
        self.temp.cleanup()

    def test_a_key_is_made_once_and_kept_private(self):
        self.assertEqual(stat.S_IRUSR | stat.S_IWUSR, stat.S_IMODE(os.stat(self.key).st_mode))
        with open(self.key + ".pub") as f:
            public = f.read().strip()
        n, e = CATALOG.public_numbers(public)
        self.assertEqual(CATALOG.KEY_BITS, n.bit_length())
        self.assertEqual(65537, e)
        self.assertTrue(any(CATALOG.fingerprint(public) in line for line in self.said))
        self.assertRegex(CATALOG.fingerprint(public), r"^[0-9A-F]{4} [0-9A-F]{4} [0-9A-F]{4} [0-9A-F]{4}$")
        with self.assertRaises(SystemExit):
            CATALOG.make_key(self.key, passphrase=False, say=self.said.append)

    def test_a_signed_catalog_checks_here_and_with_openssl(self):
        catalog, refused = CATALOG.make(self.approved, self.out, say=self.said.append, sign=self.key)
        self.assertEqual([], refused)
        self.assertEqual(["key", "signature"], list(catalog)[-2:], "the signature is the last field")
        with open(os.path.join(self.out, "catalog.json"), "rb") as f:
            data = f.read()
        self.assertEqual(catalog, json.loads(data.decode("utf-8")))
        with open(self.key + ".pub") as f:
            public = f.read().strip()
        self.assertEqual((True, public), CATALOG.verify_catalog(data))
        self.assertEqual((True, public), CATALOG.verify_catalog(data, public))
        message, value = CATALOG.split_signature(data)
        self.assertIn(b'"signature": ""', message)
        self.assertEqual(len(data) - len(value), len(message))
        with open(os.path.join(self.temp.name, "message"), "wb") as f:
            f.write(message)
        with open(os.path.join(self.temp.name, "signature"), "wb") as f:
            f.write(base64.b64decode(value))
        subprocess.run(["openssl", "pkey", "-in", self.key, "-pubout", "-out", os.path.join(self.temp.name, "public.pem")], check=True)
        checked = subprocess.run(["openssl", "dgst", "-sha256", "-verify", os.path.join(self.temp.name, "public.pem"), "-signature", os.path.join(self.temp.name, "signature"), os.path.join(self.temp.name, "message")], stdout=subprocess.PIPE)
        self.assertEqual(b"Verified OK", checked.stdout.strip())
        self.assertTrue(any("signed by " + CATALOG.fingerprint(public) in line for line in self.said), self.said)
        self.assertEqual(0, CATALOG.main(["--verify", os.path.join(self.out, "catalog.json"), "--key", self.key + ".pub"]))

    def test_a_changed_catalog_or_another_key_fails(self):
        CATALOG.make(self.approved, self.out, say=self.said.append, sign=self.key)
        path = os.path.join(self.out, "catalog.json")
        with open(path, "rb") as f:
            data = f.read()
        for changed in (data.replace(b"Crows", b"Crowz"), data.replace(b'"format": 1', b'"format":1'), data.replace(b"\n}\n", b',\n  "more": 1\n}\n')):
            self.assertNotEqual(data, changed)
            good, why = CATALOG.verify_catalog(changed)
            self.assertFalse(good, changed[-200:])
        self.assertIn("doesn't match", CATALOG.verify_catalog(data.replace(b"Crows", b"Crowz"))[1])
        self.assertIn("isn't the signature", CATALOG.verify_catalog(data.replace(b"\n}\n", b',\n  "more": 1\n}\n'))[1])
        other = os.path.join(self.temp.name, "other", "key.pem")
        CATALOG.make_key(other, passphrase=False, say=self.said.append)
        with open(other + ".pub") as f:
            other_public = f.read().strip()
        good, why = CATALOG.verify_catalog(data, other_public)
        self.assertFalse(good)
        self.assertIn("names another key", why)
        with open(path, "wb") as f:
            f.write(data.replace(b"Crows", b"Crowz"))
        self.assertEqual(1, CATALOG.main(["--verify", path]))
        self.assertFalse(CATALOG.verify_catalog(b'{"format": 1, "mods": []}')[0])
        with self.assertRaises(ValueError):
            CATALOG.public_numbers(base64.b64encode(b"\x30\x03\x02\x01\x05").decode())

    def test_the_key_never_goes_where_it_is_published(self):
        inside = os.path.join(self.out, "catalog-key.pem")
        os.makedirs(self.out)
        shutil.copy(self.key, inside)
        with self.assertRaises(SystemExit):
            CATALOG.make(self.approved, self.out, say=self.said.append, sign=inside)
        shutil.copy(self.key, os.path.join(self.approved, "key.pem"))
        with self.assertRaises(SystemExit):
            CATALOG.make(self.approved, self.out, say=self.said.append, sign=os.path.join(self.approved, "key.pem"))
        with self.assertRaises(SystemExit):
            CATALOG.make(self.approved, self.out, say=self.said.append, sign=os.path.join(self.temp.name, "missing.pem"))
        self.assertFalse(os.path.exists(os.path.join(self.out, "catalog.json")), "nothing written")


class FixtureSiteTests(unittest.TestCase):
    def test_the_games_signed_fixture_site_checks(self):
        folder = os.path.join(os.path.dirname(os.path.dirname(HERE)), "ExportedProject", "TestFixtures", "ModServers")
        with open(os.path.join(folder, "signed-site", "catalog.json"), "rb") as f:
            data = f.read()
        with open(os.path.join(folder, "signed-site.key.pub")) as f:
            public = f.read().strip()
        self.assertEqual((True, public), CATALOG.verify_catalog(data, public))
        self.assertEqual("B91A 5062 2470 E94D", CATALOG.fingerprint(public))
        catalog = json.loads(data)
        for mod in catalog["mods"]:
            for version in [mod] + mod.get("earlier", []):
                with open(os.path.join(folder, "signed-site", version["download"]), "rb") as f:
                    self.assertEqual(version["sha256"], hashlib.sha256(f.read()).hexdigest())
        self.assertEqual(["ashen", "lantern"], [r["id"] for r in catalog["revoked"]])


if __name__ == "__main__":
    unittest.main()


class BoundedReadTests(unittest.TestCase):
    def test_a_huge_mod_json_is_refused_without_reading_it_whole(self):
        import zipfile
        with tempfile.TemporaryDirectory() as folder:
            path = os.path.join(folder, "bomb-1.0.0.zip")
            with zipfile.ZipFile(path, "w", zipfile.ZIP_DEFLATED) as z:
                z.writestr("bomb/mod.json", '{"id": "bomb", "version": "1.0.0", "name": "' + "a" * (2 * 1024 * 1024) + '"}')
            with self.assertRaises(CATALOG.Refused) as refused:
                CATALOG.read_zip(path)
            self.assertIn("mod.json", str(refused.exception))
