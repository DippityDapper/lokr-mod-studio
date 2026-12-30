#!/usr/bin/env python3
"""Compiles Mod Studio's runtime package (com.lokr.studio/Runtime) without Unity, into Lokr.Studio.dll (the builder's
studio step, tools/lokr-game.py, runs it).

It compiles as Unity does for the program's player (C# 8, the 2020.3 Standalone Windows defines), as ../compile.py
compiles the game: against the Steam game's own class libraries and Managed DLLs (or --framework DIR, reference
assemblies), the merged Ironhide.Legends.dll and Ironhide.Legends.Plugins.dll that ../compile.py built (the studio's
asmdef references Data, Rules, FightView and Checks, which that assembly holds) and the Roslyn DLLs. The C# compiler is
the newest .NET SDK's (csc.dll), or --csc.

Usage: tools/unityless/studio/compile-studio.py --game GAME_DIR --build BUILD_DIR [--studio PACKAGE_DIR] [--roslyn DIR]
                                                [--framework DIR] [--csc CSC.dll]
Writes BUILD_DIR/Lokr.Studio.dll (and .log, .rsp); exit 0 when it compiled.
"""
import argparse
import glob
import importlib.util
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
spec = importlib.util.spec_from_file_location("unityless_compile", os.path.join(HERE, "..", "compile.py"))
compile_py = importlib.util.module_from_spec(spec)
spec.loader.exec_module(compile_py)

DEFAULT_STUDIO = os.path.normpath(os.path.join(HERE, "..", "..", "..", "..", "mod-studio", "packages", "com.lokr.studio"))


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--game", required=True)
    parser.add_argument("--build", required=True)
    parser.add_argument("--studio", default=DEFAULT_STUDIO)
    parser.add_argument("--roslyn")
    parser.add_argument("--csc")
    parser.add_argument("--framework")
    args = parser.parse_args()
    runtime = os.path.join(os.path.abspath(args.studio), "Runtime")
    if not os.path.isfile(os.path.join(runtime, "Lokr.Studio.asmdef")):
        sys.exit("no com.lokr.studio Runtime at %s" % runtime)
    for name in ("Ironhide.Legends.dll", "Ironhide.Legends.Plugins.dll"):
        if not os.path.isfile(os.path.join(args.build, name)):
            sys.exit("no %s in %s: run ../compile.py first" % (name, args.build))
    if args.framework and not os.path.isfile(os.path.join(args.framework, "mscorlib.dll")):
        sys.exit("no reference assemblies at %s" % args.framework)
    csc = args.csc or compile_py.find_csc()
    if not csc:
        sys.exit("no .NET SDK found (its csc.dll): install the .NET SDK 10 or later, or give --csc")
    managed = os.path.join(args.game, "legends_Data", "Managed")
    if not os.path.isfile(os.path.join(managed, "UnityEngine.CoreModule.dll")):
        sys.exit("no game at %s" % args.game)
    compile_py.SCRIPTS = runtime
    if args.roslyn:
        compile_py.ROSLYN_PLUGINS = os.path.abspath(args.roslyn)
    files = sorted(glob.glob(os.path.join(runtime, "**", "*.cs"), recursive=True))
    refs = compile_py.references(managed, args.framework, args.build, ["Ironhide.Legends.Plugins.dll", "Ironhide.Legends.dll"])
    ok = compile_py.compile_one(csc, "Lokr.Studio", files, refs, args.build, unsafe=False)
    sys.exit(0 if ok else 1)


if __name__ == "__main__":
    main()
