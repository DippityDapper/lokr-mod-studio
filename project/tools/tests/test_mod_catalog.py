"""The mod server maker (tools/mod-catalog.py): a folder of approved mod zips made into catalog.json, mods/ and
pictures/ (every field as docs/modding/mod-servers.md says, addresses relative to the catalog, size and SHA-256 of the
zip served, C# marked, needs and gameApi from mod.json, the picture inside the zip or beside it, the description from
mod.json or beside it); zips refused for entries escaping the mod's folder (.., absolute, drive, backslash, link, two
top folders), for what Share this mod leaves out, for a missing or wrong mod.json, a bad picture or a second zip of the
same mod; nothing written while one is refused unless --keep-going; files the catalog no longer names taken out.

Usage: python3 -m unittest discover -s tools/tests (tools/proof.sh runs it first)
"""
import hashlib
import importlib.util
import io
import json
import os
import struct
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
        self.assertEqual(["id", "name", "author", "version", "description", "picture", "download", "size", "sha256", "needs", "gameApi", "csharp", "updated"], list(hero))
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


if __name__ == "__main__":
    unittest.main()
