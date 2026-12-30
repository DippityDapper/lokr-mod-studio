"""Recipes (tools/recipe.py): a file made from a rip comes back exactly from the rip and the recipe,
which holds only the lines the rip hasn't. A Unity asset's GUIDs and IDs (AssetRipper's numbering, different in each
rip) come back as the project numbered them, and so do Unity's trailing spaces and the project's line endings; a line
the rip has anywhere is taken from it, never written into the recipe; a rip whose lines changed is refused.

Usage: python3 -m unittest discover -s tools/tests (tools/proof.sh runs it first)
"""
import importlib.util
import os
import tempfile
import unittest

HERE = os.path.dirname(os.path.abspath(__file__))
SPEC = importlib.util.spec_from_file_location("recipe", os.path.join(os.path.dirname(HERE), "recipe.py"))
RECIPE = importlib.util.module_from_spec(SPEC)
SPEC.loader.exec_module(RECIPE)

RIP_ASSET = (b"--- !u!1 &1234567890\nGameObject:\n  m_Name: Orc\n  m_Script: {fileID: 11500000, guid: 0123456789abcdef0123456789abcdef}\n"
             b"  m_AtlasName:\n")
RIP_CODE = b"public class Orc\r\n{\r\n\tpublic int health = 12; // the orc's health as the game has it\r\n}\r\n"


class RecipeTests(unittest.TestCase):
    def rip(self, folder):
        for path, data in (("ExportedProject/Assets/Orc.prefab", RIP_ASSET), ("ExportedProject/Assets/Orc.cs", RIP_CODE)):
            os.makedirs(os.path.dirname(os.path.join(folder, path)), exist_ok=True)
            with open(os.path.join(folder, path), "wb") as f:
                f.write(data)

    def test_a_changed_asset_and_code_come_back_exactly(self):
        """Renumbered, a trailing space Unity added, LF endings and a line of ours: rebuilt byte for byte; our line is
        the only text in the recipe."""
        ours_asset = (b"--- !u!1 &987654321\nGameObject:\n  m_Name: Orc\n  m_Script: {fileID: 11500000, guid: fedcba9876543210fedcba9876543210}\n"
                      b"  m_AtlasName: \n")
        ours_code = b"public class Orc\n{\n\tpublic int health = 12; // the orc's health as the game has it\n\tpublic bool modded = true; // a line of ours\n}\n"
        with tempfile.TemporaryDirectory() as folder:
            self.rip(folder)
            for path, data in (("ExportedProject/Assets/Game/Orc.prefab", ours_asset), ("ExportedProject/Assets/Scripts/Orc.cs", ours_code)):
                rip = RECIPE.Rip(folder)
                rip.load({RECIPE.key(RECIPE.shape(line, RECIPE.numbered(path))[0]) for line in RECIPE.split(data)})
                source = "ExportedProject/Assets/" + os.path.basename(path)
                parts = RECIPE.pieces(path, data, rip, source)
                record = {"path": path, "sha": RECIPE.sha(data), "pieces": parts}
                self.assertEqual(data, RECIPE.rebuild(record, RECIPE.Rip(folder)))
                ours = "".join(piece[0] for piece in parts if len(piece) == 1)
                self.assertEqual("" if path.endswith(".prefab") else "\tpublic bool modded = true; // a line of ours\n", ours)

    def test_an_edited_line_keeps_only_our_change(self):
        """A line of ours that is the game's line edited is that line plus our change: the recipe holds "&& !modded" and
        the rip's line number, never the rest of the line."""
        ours_code = b"public class Orc\r\n{\r\n\tpublic int health = 12 && !modded; // the orc's health as the game has it\r\n}\r\n"
        with tempfile.TemporaryDirectory() as folder:
            self.rip(folder)
            path = "ExportedProject/Assets/Orc.cs"
            rip = RECIPE.Rip(folder)
            rip.load({RECIPE.key(RECIPE.shape(line, False)[0]) for line in RECIPE.split(ours_code)})
            parts = RECIPE.edits(path, RECIPE.pieces(path, ours_code, rip, path), rip, path)
            record = {"path": path, "sha": RECIPE.sha(ours_code), "pieces": parts}
            self.assertEqual(ours_code, RECIPE.rebuild(record, RECIPE.Rip(folder)))
            edits = [piece for piece in parts if len(piece) == 8]
            self.assertEqual(1, len(edits))
            self.assertEqual([" && !modded"], [op for op in edits[0][4] if isinstance(op, str)])
            self.assertFalse(any(len(piece) == 1 for piece in parts), "no text of ours but the change")

    def test_lines_listed_in_another_order_are_found_where_they_are(self):
        """AssetRipper's path_id_map.json lists the game's files in the order the install's drive gives them (btrfs by
        creation, ext4 by hash): a run of its lines the recipe names by line is taken from wherever that file has it now,
        and the file is rebuilt byte for byte."""
        first = b'{\n  "Files": [\n    {\n      "Name": "a",\n      "Assets": [\n        {\n          "PathID": 1\n        }\n      ]\n    },\n'
        second = b'    {\n      "Name": "b",\n      "Assets": []\n    }\n  ]\n}\n'
        listing = "AuxiliaryFiles/path_id_map.json"
        ours = b'{\n  "settings": [\n        {\n          "PathID": 1\n        }\n  ]\n}\n'
        with tempfile.TemporaryDirectory() as folder:
            os.makedirs(os.path.join(folder, "AuxiliaryFiles"))
            with open(os.path.join(folder, listing), "wb") as f:
                f.write(first + second)
            path = "ExportedProject/Assets/Resources/ours.json"
            rip = RECIPE.Rip(folder)
            rip.load({RECIPE.key(RECIPE.shape(line, False)[0]) for line in RECIPE.split(ours)})
            record = {"path": path, "sha": RECIPE.sha(ours), "pieces": RECIPE.pieces(path, ours, rip, None)}
            self.assertTrue(any(len(piece) == 7 and piece[0] == listing and piece[1] == 5 for piece in record["pieces"]))
            with open(os.path.join(folder, listing), "wb") as f:
                f.write(b'{\n  "Files": [\n    {\n      "Name": "b",\n      "Assets": []\n    },\n' + first[len(b'{\n  "Files": [\n'):].replace(b"    },\n", b"    }\n") + b"  ]\n}\n")
            self.assertEqual(ours, RECIPE.rebuild(record, RECIPE.Rip(folder)))

    def test_the_exported_project_is_a_source_before_auxiliary_files(self):
        """A line both have is taken from the exported project, whose files don't depend on the drive's order."""
        with tempfile.TemporaryDirectory() as folder:
            self.rip(folder)
            os.makedirs(os.path.join(folder, "AuxiliaryFiles"))
            with open(os.path.join(folder, "AuxiliaryFiles/path_id_map.json"), "wb") as f:
                f.write(RIP_CODE)
            rip = RECIPE.Rip(folder)
            k = RECIPE.key(RECIPE.shape(RIP_CODE.splitlines(keepends=True)[2], False)[0])
            rip.load({k})
            self.assertEqual("ExportedProject/Assets/Orc.cs", rip.index[k][0])

    def test_a_rip_with_other_lines_is_refused(self):
        """The recipe's run of lines is checked against the rip's: a different game version's file is said, not used."""
        with tempfile.TemporaryDirectory() as folder:
            self.rip(folder)
            path = "ExportedProject/Assets/Orc.cs"
            rip = RECIPE.Rip(folder)
            rip.load({RECIPE.key(RECIPE.shape(line, False)[0]) for line in RECIPE.split(RIP_CODE)})
            record = {"path": path, "sha": RECIPE.sha(RIP_CODE), "pieces": RECIPE.pieces(path, RIP_CODE, rip, path)}
            with open(os.path.join(folder, path), "wb") as f:
                f.write(RIP_CODE.replace(b"12", b"99"))
            with self.assertRaises(ValueError):
                RECIPE.rebuild(record, RECIPE.Rip(folder))


if __name__ == "__main__":
    unittest.main()
