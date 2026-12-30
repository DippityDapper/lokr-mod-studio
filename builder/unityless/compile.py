#!/usr/bin/env python3
"""Compiles the reconstruction's runtime code without Unity, against a Steam game's own Managed DLLs.

Two assemblies, named as the shipped ones so the shipped scenes and bundles find their scripts:
  Ironhide.Legends.Plugins.dll  the Plugins folder (tk2d and the rest)
  Ironhide.Legends.dll          the main assembly plus everything the reconstruction split out of it
                                (Rules, Data, Checks, FightView, Content, Content.Fights, ModTools) and
                                the two DOTween modules moved into the DOTween folder
Third-party assemblies and Assembly-CSharp are the shipped ones (the reconstruction doesn't change them).

Compiled against the game's own class libraries (its Managed/ mscorlib, System*, netstandard: Unity's Mono, exactly
what the code runs on; nothing to download), or with --framework DIR against reference assemblies such as the .NET
Framework 4.7.2 ones (NuGet Microsoft.NETFramework.ReferenceAssemblies.net472, the profile Unity compiles against):
both give the same member references (2026-12-23). The game's mscorlib has public types the reference assemblies don't
(System.Collections.Generic.CollectionExtensions), so a name both it and our code define must be written in full.
Sources: the project's Assets/Scripts, or --scripts DIR (e.g. a `git archive HEAD` copy, away from edits in progress);
the Roslyn DLLs the game code compiles mods with from --roslyn DIR (default the project's Assets/Plugins/Roslyn).
The C# compiler is the newest .NET SDK's (csc.dll), or --csc: a csc.dll, or the builder's own lokr-csc.dll (unityless/csc:
csc's command line compiled by the game's Roslyn on the .NET runtime alone, what the installer carries), run with dotnet.

Usage: tools/unityless/compile.py --game GAME_DIR --out OUT_DIR [--scripts DIR] [--roslyn DIR] [--framework DIR]
                                  [--csc CSC.dll] [--only plugins|main]
Prints the error count per assembly and the errors grouped by code; the full output goes to OUT_DIR/*.log.
"""
import argparse
import collections
import glob
import os
import re
import subprocess
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
PROJECT = os.path.normpath(os.path.join(HERE, "..", "..", "ExportedProject"))
SCRIPTS = os.path.join(PROJECT, "Assets", "Scripts")
ROSLYN_PLUGINS = os.path.join(PROJECT, "Assets", "Plugins", "Roslyn")

MERGED = ["Ironhide.Legends", "Ironhide.Legends.Rules", "Ironhide.Legends.Data", "Ironhide.Legends.Checks",
          "Ironhide.Legends.FightView", "Ironhide.Legends.Content", "Ironhide.Legends.Content.Fights",
          "Ironhide.Legends.ModTools"]
MERGED_EXTRA = ["DOTween/DG/Tweening/DOTweenModulePhysics.cs", "DOTween/DG/Tweening/DOTweenModuleUtils.cs"]
OWN = {"Ironhide.Legends.dll", "Ironhide.Legends.Plugins.dll"}
NOT_REFERENCED = {"Assembly-CSharp.dll", "Coffee.UIParticle.Demo.dll"}

DEFINES = ["UNITY_2020_3_18", "UNITY_2020_3", "UNITY_2020", "UNITY_5_3_OR_NEWER", "UNITY_5_4_OR_NEWER",
           "UNITY_5_5_OR_NEWER", "UNITY_5_6_OR_NEWER", "UNITY_2017_1_OR_NEWER", "UNITY_2017_2_OR_NEWER",
           "UNITY_2017_3_OR_NEWER", "UNITY_2017_4_OR_NEWER", "UNITY_2018_1_OR_NEWER", "UNITY_2018_2_OR_NEWER",
           "UNITY_2018_3_OR_NEWER", "UNITY_2018_4_OR_NEWER", "UNITY_2019_1_OR_NEWER", "UNITY_2019_2_OR_NEWER",
           "UNITY_2019_3_OR_NEWER", "UNITY_2019_4_OR_NEWER", "UNITY_2020_1_OR_NEWER", "UNITY_2020_2_OR_NEWER",
           "UNITY_2020_3_OR_NEWER", "PLATFORM_ARCH_64", "UNITY_64", "UNITY_STANDALONE_WIN", "UNITY_STANDALONE",
           "PLATFORM_STANDALONE_WIN", "PLATFORM_STANDALONE", "ENABLE_MONO", "NET_4_6", "ENABLE_AUDIO",
           "ENABLE_PHYSICS", "ENABLE_UNITYWEBREQUEST", "ENABLE_UNITYEVENTS", "ENABLE_VIDEO", "ENABLE_WWW",
           "ENABLE_LEGACY_INPUT_MANAGER", "ENABLE_MANAGED_JOBS", "ENABLE_MONO_BDWGC", "ENABLE_SCRIPTING_GC_WBARRIERS",
           "PLATFORM_SUPPORTS_MONO", "CSHARP_7_OR_LATER", "CSHARP_7_3_OR_NEWER", "TRACE"]


def sources(folder):
    """Every runtime .cs file under a script folder (no Editor folders)."""
    found = []
    for path in glob.glob(os.path.join(SCRIPTS, folder, "**", "*.cs"), recursive=True):
        parts = os.path.relpath(path, SCRIPTS).split(os.sep)
        if "Editor" in parts:
            continue
        found.append(path)
    return sorted(found)


FRAMEWORK = ["mscorlib", "System", "System.Core", "System.Runtime.Serialization", "System.Xml", "System.Xml.Linq",
             "System.Numerics", "System.Net.Http", "System.IO.Compression", "System.IO.Compression.FileSystem",
             "System.Data", "System.Drawing", "System.ComponentModel.Composition", "System.Configuration",
             "System.Transactions"]
REFERENCE_ONLY = ["Microsoft.CSharp"]


def references(managed, framework, out, own):
    """The class libraries (the game's own, or reference assemblies) and the shipped DLLs this build compiles against,
    plus the Roslyn DLLs and our own earlier outputs."""
    if framework:
        refs = [os.path.join(framework, name + ".dll") for name in FRAMEWORK + REFERENCE_ONLY]
        refs += sorted(glob.glob(os.path.join(framework, "Facades", "*.dll")))
    else:
        refs = [os.path.join(managed, name + ".dll") for name in FRAMEWORK + ["netstandard"]]
    for path in sorted(glob.glob(os.path.join(managed, "*.dll"))):
        name = os.path.basename(path)
        if name in OWN or name in NOT_REFERENCED or name in ("mscorlib.dll", "netstandard.dll"):
            continue
        if name.startswith("System") or name.startswith("Mono."):
            continue
        refs.append(path)
    refs += sorted(glob.glob(os.path.join(ROSLYN_PLUGINS, "*.dll")))
    missing = [r for r in refs if not os.path.isfile(r)]
    if missing:
        sys.exit("missing references: " + ", ".join(missing))
    refs += [os.path.join(out, name) for name in own]
    return refs


def tool_command(path):
    """How to run one of the builder's .NET tools: a .dll with the .NET runtime (dotnet), anything else directly."""
    return ["dotnet", path] if path.lower().endswith(".dll") else [path]


def find_csc():
    """The newest installed .NET SDK's C# compiler (csc.dll), or None."""
    try:
        listed = subprocess.run(["dotnet", "--list-sdks"], capture_output=True, text=True).stdout
    except OSError:
        return None
    found = []
    for line in listed.splitlines():
        match = re.match(r"(\d+)\.(\d+)\.(\d+)\S* \[(.*)\]", line.strip())
        if match:
            csc = os.path.join(match.group(4), line.split()[0], "Roslyn", "bincore", "csc.dll")
            if os.path.isfile(csc):
                found.append((tuple(int(g) for g in match.groups()[:3]), csc))
    return max(found)[1] if found else None


def compile_one(csc, name, files, refs, out, unsafe=True):
    rsp = os.path.join(out, name + ".rsp")
    with open(rsp, "w") as f:
        f.write("-nologo\n-nostdlib+\n-target:library\n-langversion:8\n-deterministic\n-optimize+\n")
        f.write("-debug:portable\n-nowarn:0169,0414,0649,0618,0108,0114,0162,0219,0436,1998,4014\n")
        if unsafe:
            f.write("-unsafe\n")
        f.write("-define:%s\n" % ";".join(DEFINES))
        f.write('-out:"%s"\n' % os.path.join(out, name + ".dll"))
        for r in refs:
            f.write('-r:"%s"\n' % r)
        for s in files:
            f.write('"%s"\n' % s)
    log = os.path.join(out, name + ".log")
    os.makedirs(out, exist_ok=True)
    with open(log, "w") as f:
        rc = subprocess.call(tool_command(csc) + ["-noconfig", "@" + rsp], stdout=f, stderr=subprocess.STDOUT)
    text = open(log, errors="replace").read()
    errors = [l for l in text.splitlines() if re.search(r"error [A-Z]+\d+:", l)]
    codes = collections.Counter(re.search(r"error ([A-Z]+\d+):", l).group(1) for l in errors)
    print("%s: %d files, exit %d, %d errors" % (name, len(files), rc, len(errors)))
    for code, n in codes.most_common(20):
        sample = next(l for l in errors if ("error %s:" % code) in l)
        print("  %5d %s  e.g. %s" % (n, code, os.path.relpath(sample, SCRIPTS)[:220]))
    return rc == 0


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--game", required=True)
    parser.add_argument("--out", required=True)
    parser.add_argument("--csc")
    parser.add_argument("--only")
    parser.add_argument("--scripts")
    parser.add_argument("--roslyn")
    parser.add_argument("--framework")
    args = parser.parse_args()
    global SCRIPTS, ROSLYN_PLUGINS
    if args.scripts:
        SCRIPTS = os.path.abspath(args.scripts)
    if args.roslyn:
        ROSLYN_PLUGINS = os.path.abspath(args.roslyn)
    if args.framework and not os.path.isfile(os.path.join(args.framework, "mscorlib.dll")):
        sys.exit("no reference assemblies at %s" % args.framework)
    args.csc = args.csc or find_csc()
    if not args.csc:
        sys.exit("no .NET SDK found (its csc.dll): install the .NET SDK 10 or later, or give --csc")
    managed = os.path.join(args.game, "legends_Data", "Managed")
    if not os.path.isfile(os.path.join(managed, "UnityEngine.CoreModule.dll")):
        sys.exit("no game at %s" % args.game)
    os.makedirs(args.out, exist_ok=True)
    ok = True
    if args.only in (None, "plugins"):
        ok &= compile_one(args.csc, "Ironhide.Legends.Plugins", sources("Ironhide.Legends.Plugins"),
                          references(managed, args.framework, args.out, []), args.out)
    if args.only in (None, "main"):
        files = [f for folder in MERGED for f in sources(folder)] + [os.path.join(SCRIPTS, p) for p in MERGED_EXTRA]
        ok &= compile_one(args.csc, "Ironhide.Legends", files,
                          references(managed, args.framework, args.out, ["Ironhide.Legends.Plugins.dll"]), args.out)
    sys.exit(0 if ok else 1)


if __name__ == "__main__":
    main()
