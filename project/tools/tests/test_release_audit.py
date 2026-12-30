"""The release audit (tools/release-audit.py): GUIDs, long IDs and trailing spaces don't make a
file differ (AssetRipper numbers anew on each run; Unity writes "key: "), and each HEAD file gets its kind: the game's
decompiled code, unchanged, moved, renumbered, changed, a binary to check, or a text whose lines decide.

Usage: python3 -m unittest discover -s tools/tests (tools/proof.sh runs it first)
"""
import importlib.util
import os
import unittest

HERE = os.path.dirname(os.path.abspath(__file__))
SPEC = importlib.util.spec_from_file_location("release_audit", os.path.join(os.path.dirname(HERE), "release-audit.py"))
AUDIT = importlib.util.module_from_spec(SPEC)
SPEC.loader.exec_module(AUDIT)


class AuditTests(unittest.TestCase):
    def test_numbering_and_saving_again_are_not_changes(self):
        """Two exports of one asset differ only in GUIDs, file IDs and Unity's trailing spaces."""
        a = b"guid: 0123456789abcdef0123456789abcdef\nfileID: -1234567890\nm_Name:\r\n"
        b = b"guid: fedcba9876543210fedcba9876543210\nfileID: 987654321\nm_Name: \n"
        self.assertEqual(AUDIT.normalized(a), AUDIT.normalized(b))

    def test_each_file_gets_its_kind(self):
        """Kinds by content first (exact, then normalized), then by path; new binaries in game folders are checked."""
        base = {"A/x.cs": ("1", "d1"), "A/y.prefab": ("2", "d2"), "A/z.png": ("3", None), "A/w.cs": ("4", "d4"), "A/gone.mat": ("5", "d5")}
        head = {"A/x.cs": ("1", "d1"), "B/y.prefab": ("9", "d2"), "B/z.png": ("3", None), "A/w.cs": ("8", "d8"),
                "ExportedProject/Assets/Game/new.wav": ("7", None), "mine.md": ("6", "d6"), "scripts-baseline/q.cs": ("0", "d0")}
        kinds, deleted = AUDIT.classify(base, head, {"scripts-baseline/q.cs"})
        self.assertEqual("unchanged", kinds["A/x.cs"][0])
        self.assertEqual("renumbered", kinds["B/y.prefab"][0])
        self.assertEqual("moved", kinds["B/z.png"][0])
        self.assertEqual("changed", kinds["A/w.cs"][0])
        self.assertEqual("check", kinds["ExportedProject/Assets/Game/new.wav"][0])
        self.assertEqual("pending", kinds["mine.md"][0])
        self.assertEqual("baseline", kinds["scripts-baseline/q.cs"][0])
        self.assertEqual(["A/gone.mat"], deleted)


if __name__ == "__main__":
    unittest.main()
