#!/usr/bin/env python3
"""Converts Lua map-quest files to JSON quests plus C# hook classes.

Usage: tools/archive/luaconv/convert_quests.py <lua files or folders> --json DIR --cs DIR --namespace NS [--class-prefix P] [--dry-run]
Writes <name>.json per Lua file (an object for one quest, an array for several) and <ClassName>.cs when the file
needs C# hooks (the class named after its first quest, after the prefix given: a mod's own hook names). Prints every hook it generated and every file it refused (left in Lua, with the reason).
"""
import argparse
import json
import os
import re
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import quests as Q


def class_name_for(quests, path):
    for quest in quests:
        if quest.get("id"):
            return re.sub(r"\W", "_", quest["id"])
    return re.sub(r"\W", "_", os.path.splitext(os.path.basename(path))[0])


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
        source = open(path, encoding="utf-8-sig").read()
        try:
            probe = Q.QuestFile(source, "Probe")
            ids = probe.convert()
            qf = Q.QuestFile(source, args.class_prefix + class_name_for(ids, path))
            qf.convert()
            data = qf.json_quests()
        except (Q.Unsupported, ValueError, KeyError) as reason:
            refused.append((path, str(reason)))
            continue
        if not data:
            refused.append((path, "no quests"))
            continue
        converted += 1
        hooks += len(qf.hooks.methods)
        name = os.path.splitext(os.path.basename(path))[0]
        if not args.dry_run:
            os.makedirs(args.json, exist_ok=True)
            with open(os.path.join(args.json, name + ".json"), "w", encoding="utf-8") as f:
                json.dump(data[0] if len(data) == 1 else data, f, indent="\t", ensure_ascii=False)
                f.write("\n")
            if qf.hooks.methods or qf.hooks.statics:
                os.makedirs(args.cs, exist_ok=True)
                with open(os.path.join(args.cs, qf.class_name + ".cs"), "w", encoding="utf-8") as f:
                    f.write(qf.hooks.render(args.namespace, "Behaviour for the " + ", ".join(q["id"] for q in data) + " quest" + ("s" if len(data) > 1 else "") + " (" + name + ".json), converted from Lua."))
        hook_names = [m[0] for m in qf.hooks.methods]
        print("CONVERTED %s -> %d quest(s), %d hook(s)%s%s" % (os.path.relpath(path), len(data), len(hook_names), (": " + ", ".join(hook_names)) if hook_names else "", "".join("\n    note: " + n for n in qf.notes + qf.hooks.warnings)))
    for path, reason in refused:
        print("REFUSED %s: %s" % (os.path.relpath(path), reason))
    print("SUMMARY %d converted, %d refused, %d hooks" % (converted, len(refused), hooks))


if __name__ == "__main__":
    main()
