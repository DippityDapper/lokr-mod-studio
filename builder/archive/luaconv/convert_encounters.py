#!/usr/bin/env python3
"""Converts encounter Lua files to encounter JSON plus C# hook classes.

Usage: tools/archive/luaconv/convert_encounters.py <lua files or folders> --json DIR --cs DIR --namespace NS [--class-prefix P] [--dry-run]

One JSON file per encounter (named after it, as the game looks it up), plus a C# class with the
encounter's hooks when it needs any (named after the encounter, after the prefix given: a mod's own
hook names). Files that can't be converted are refused with the reason.
"""

import argparse
import json
import os
import re
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))

import encounters as E  # noqa: E402
from quests import Unsupported  # noqa: E402


def class_name_for(encounter):
    parts = re.split(r"[^A-Za-z0-9]+", encounter)
    name = "".join(p[:1].upper() + p[1:] for p in parts if p)
    return ("Encounter" + name) if not name[:1].isalpha() else name


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("inputs", nargs="+")
    ap.add_argument("--json", required=True)
    ap.add_argument("--cs", required=True)
    ap.add_argument("--namespace", required=True)
    ap.add_argument("--class-prefix", default="")
    ap.add_argument("--dry-run", action="store_true")
    args = ap.parse_args()
    files = []
    for item in args.inputs:
        if os.path.isdir(item):
            for d, _, fs in os.walk(item):
                files += [os.path.join(d, f) for f in sorted(fs) if f.endswith((".txt", ".lua"))]
        else:
            files.append(item)
    converted, refused, hooks = 0, [], 0
    for path in sorted(files):
        encounter = os.path.splitext(os.path.basename(path))[0]
        source = open(path, encoding="utf-8-sig").read()
        try:
            ef = E.EncounterFile(source, args.class_prefix + class_name_for(encounter), encounter)
            data = ef.convert()
        except (Unsupported, ValueError, KeyError) as reason:
            refused.append((path, str(reason)))
            continue
        converted += 1
        hooks += len(ef.hooks.methods)
        if not args.dry_run:
            os.makedirs(args.json, exist_ok=True)
            with open(os.path.join(args.json, encounter + ".json"), "w", encoding="utf-8") as f:
                json.dump(data, f, indent="\t", ensure_ascii=False)
                f.write("\n")
            if ef.hooks.methods:
                os.makedirs(args.cs, exist_ok=True)
                with open(os.path.join(args.cs, ef.hooks.class_name + ".cs"), "w", encoding="utf-8") as f:
                    f.write(ef.hooks.render(args.namespace, "Behaviour for the " + encounter + " encounter (" + encounter + ".json), converted from Lua."))
        hook_names = [m[0] for m in ef.hooks.methods]
        print("CONVERTED %s -> %d cinematic(s), %d hook(s)%s%s" % (os.path.relpath(path), len(data["cinematics"]), len(hook_names), (": " + ", ".join(hook_names)) if hook_names else "", "".join("\n    note: " + n for n in ef.notes + ef.hooks.warnings)))
    for path, reason in refused:
        print("REFUSED %s: %s" % (os.path.relpath(path), reason))
    print("SUMMARY %d converted, %d refused, %d hooks" % (converted, len(refused), hooks))


if __name__ == "__main__":
    main()
