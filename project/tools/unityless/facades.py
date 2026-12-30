#!/usr/bin/env python3
"""Forwarding assemblies for the moddable copy made without Unity, so mods' asset bundles load their scripts.

The copy compiles the reconstruction's code into one Ironhide.Legends.dll (the name the Steam game's own scenes and
bundles give their scripts), but a mod's bundle built with Unity from the reconstruction names the assembly each script
is in there (Ironhide.Legends.FightView.dll, .Rules.dll, ...). This writes one small assembly per such name holding
only type forwarders to Ironhide.Legends.dll (every public top-level type), and with --copy puts them in the copy's
Managed folder and lists them in its ScriptingAssemblies.json, so Unity finds those scripts by the names the bundles
give them. Nothing of the game is in them.

They are compiled as compile.py compiles the code: against the game's own class libraries (or --framework DIR), by
the newest .NET SDK's C# compiler (or --csc); tools/lokr-game.py runs this in its copy step.

Usage: tools/unityless/facades.py --game GAME_DIR --build BUILD_DIR --patcher PATCHER [--copy COPY_DIR] [--framework DIR] [--csc CSC.dll]
"""
import argparse
import importlib.util
import json
import os
import shutil
import subprocess
import sys

HERE = os.path.dirname(os.path.abspath(__file__))


def load_compile():
    spec = importlib.util.spec_from_file_location("unityless_compile", os.path.join(HERE, "compile.py"))
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    return module


def forwarders(types):
    """C# source forwarding every listed type (Namespace.Name, generic ones with `arity) to where it is compiled."""
    lines = []
    for name in types:
        arity = 0
        if "`" in name:
            name, count = name.split("`", 1)
            arity = int(count)
        lines.append("[assembly: System.Runtime.CompilerServices.TypeForwardedTo(typeof(global::%s%s))]" % (name, "<" + "," * (arity - 1) + ">" if arity else ""))
    return "\n".join(lines) + "\n"


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--game", required=True)
    parser.add_argument("--build", required=True)
    parser.add_argument("--patcher", required=True)
    parser.add_argument("--copy")
    parser.add_argument("--framework")
    parser.add_argument("--csc")
    args = parser.parse_args()
    compile_py = load_compile()
    managed = os.path.join(args.game, "legends_Data", "Managed")
    framework = args.framework
    csc = args.csc or compile_py.find_csc()
    if not csc:
        sys.exit("no .NET SDK found (its csc.dll): install the .NET SDK 10 or later, or give --csc")
    merged = os.path.join(args.build, "Ironhide.Legends.dll")
    types = subprocess.run(compile_py.tool_command(args.patcher) + ["types", merged], check=True, capture_output=True, text=True).stdout.split()
    source = os.path.join(args.build, "Forwarders.cs")
    with open(source, "w") as f:
        f.write(forwarders(types))
    refs = compile_py.references(managed, framework, args.build, ["Ironhide.Legends.Plugins.dll", "Ironhide.Legends.dll"])
    names = [n for n in compile_py.MERGED if n != "Ironhide.Legends"]
    ok = all(compile_py.compile_one(csc, name, [source], refs, args.build, unsafe=False) for name in names)
    if not ok:
        sys.exit(1)
    print("facades: %d forwarded types in %s" % (len(types), ", ".join(names)))
    if args.copy:
        data = os.path.join(args.copy, "legends_Data")
        for name in names:
            shutil.copy(os.path.join(args.build, name + ".dll"), os.path.join(data, "Managed"))
        path = os.path.join(data, "ScriptingAssemblies.json")
        with open(path) as f:
            listed = json.load(f)
        for name in names:
            if name + ".dll" not in listed["names"]:
                listed["names"].append(name + ".dll")
                listed["types"].append(16)
        with open(path, "w") as f:
            json.dump(listed, f, separators=(",", ":"))
        print("facades: put in %s and listed in ScriptingAssemblies.json" % data)


if __name__ == "__main__":
    main()
