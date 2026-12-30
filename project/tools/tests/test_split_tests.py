"""The proof's split of the game's EditMode tests into halves (tools/split-tests.py): test files that name
each other's classes stay in one half, helpers are in both, the halves balance by the recorded times, and the same files
and record give the same halves.

Usage: python3 -m unittest discover -s tools/tests (tools/proof.sh runs it first)
"""
import importlib.util
import os
import tempfile
import unittest

HERE = os.path.dirname(os.path.abspath(__file__))
SPEC = importlib.util.spec_from_file_location("split_tests", os.path.join(os.path.dirname(HERE), "split-tests.py"))
SPLIT = importlib.util.module_from_spec(SPEC)
SPEC.loader.exec_module(SPLIT)


def files(folder, sources):
    for name, text in sources.items():
        with open(os.path.join(folder, name), "w") as f:
            f.write(text)
    return SPLIT.test_files(folder)


TEST = "public class %s\n{\n\t[Test]\n\tpublic void Works() { %s }\n}\n"


class SplitTests(unittest.TestCase):
    def test_files_using_each_other_stay_together_and_helpers_are_in_both(self):
        """A test file naming another's class is in that file's half; a file without tests is in neither list, so both
        halves keep it; every test file is in exactly one half."""
        with tempfile.TemporaryDirectory() as folder:
            found = files(folder, {
                "Uses.cs": TEST % ("UsesTests", "UsedTests.Helper();"),
                "Used.cs": TEST % ("UsedTests", ""),
                "Alone.cs": TEST % ("AloneTests", ""),
                "Helper.cs": "public static class Helper\n{\n}\n",
            })
            first, second = SPLIT.halves(found, {"UsesTests": 5.0, "UsedTests": 5.0, "AloneTests": 9.0})
            self.assertEqual(["Alone.cs", "Used.cs", "Uses.cs"], sorted(first + second))
            together = first if "Uses.cs" in first else second
            self.assertIn("Used.cs", together)
            self.assertNotIn("Helper.cs", first + second)
            self.assertEqual(["Alone.cs"], sorted(first if "Alone.cs" in first else second), "9 s against the pair's 10")

    def test_the_same_files_and_record_split_the_same_way(self):
        with tempfile.TemporaryDirectory() as folder:
            found = files(folder, {"%s.cs" % n: TEST % (n, "") for n in ("ATests", "BTests", "CTests", "DTests")})
            seconds = {"ATests": 3.0, "BTests": 3.0, "CTests": 3.0, "DTests": 3.0}
            self.assertEqual(SPLIT.halves(found, seconds), SPLIT.halves(dict(reversed(list(found.items()))), seconds))

    def test_a_helper_naming_a_test_class_is_found(self):
        """Such a helper would stop the half without that test file compiling: the split refuses it."""
        with tempfile.TemporaryDirectory() as folder:
            found = files(folder, {"Used.cs": TEST % ("UsedTests", ""), "Helper.cs": "public static class Helper\n{\n\tstatic UsedTests t;\n}\n"})
            self.assertEqual([("Helper.cs", "UsedTests")], SPLIT.helpers_naming_tests(found))


if __name__ == "__main__":
    unittest.main()
