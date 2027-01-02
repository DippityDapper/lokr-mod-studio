Fixture mods of the review tool's tests (tools/tests/test_mod_review.py), which zip them up:
clean/ a small clean mod (a unit, its text, one C# hook), update-sneaky/ its next version with a C# change that sends a
file to a web address, clash/ another modder's mod with the same name, unit and text keys. The refused cases (DLLs,
programs, zip bombs, copies of game files, ...) are made by the tests themselves.
