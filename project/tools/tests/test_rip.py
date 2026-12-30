"""The rip (tools/rip.py): it refuses a folder that isn't the game's install and an output folder
holding anything, before starting AssetRipper; the settings it can set start from the defaults every export used.
Ripping itself is proven on the real install (AE1), not here.

Usage: python3 -m unittest discover -s tools/tests (tools/proof.sh runs it first)
"""
import importlib.util
import os
import tempfile
import unittest

HERE = os.path.dirname(os.path.abspath(__file__))
SPEC = importlib.util.spec_from_file_location("rip", os.path.join(os.path.dirname(HERE), "rip.py"))
RIP = importlib.util.module_from_spec(SPEC)
SPEC.loader.exec_module(RIP)


class RipTests(unittest.TestCase):
    def test_wrong_folders_are_refused_first(self):
        """No legends.exe: not the install; an output folder with a file in it: not empty. AssetRipper never starts."""
        with tempfile.TemporaryDirectory() as install, tempfile.TemporaryDirectory() as out:
            with self.assertRaises(RuntimeError) as no_game:
                RIP.rip(install, os.path.join(out, "rip"), "/nonexistent/ripper")
            self.assertIn("legends.exe", str(no_game.exception))
            open(os.path.join(install, "legends.exe"), "w").close()
            open(os.path.join(out, "kept.txt"), "w").close()
            with self.assertRaises(RuntimeError) as busy:
                RIP.rip(install, out, "/nonexistent/ripper")
            self.assertIn("isn't empty", str(busy.exception))

    def test_settings_start_from_the_exports_defaults(self):
        """Scripts Hybrid, sprites YAML, shaders dummy, images PNG: what every export of the reconstruction used."""
        self.assertEqual("Hybrid", RIP.DEFAULTS["ScriptExportMode"])
        self.assertEqual("Yaml", RIP.DEFAULTS["SpriteExportMode"])
        self.assertEqual("Dummy", RIP.DEFAULTS["ShaderExportMode"])
        self.assertEqual("Png", RIP.DEFAULTS["ImageExportFormat"])


if __name__ == "__main__":
    unittest.main()
