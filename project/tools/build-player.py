#!/usr/bin/env python3
"""Builds the moddable game's player for the system it runs on, and smoke-tests it: on Windows
builds/windows/legends.exe, on Linux builds/linux/legends.x86_64 (builder/lokr-build.py's player step runs it).

Usage: tools/build-player.py [bundles|player|smoke|smoke-mods|all] [--unity PATH] [--out DIR] [--profile-ok]
  bundles     every asset bundle for this system's player, built from the project (Windows: the Windows bundles the
              Editor loads too, StreamingAssets/AssetBundles/WindowsEditor; Linux: StreamingAssets/AssetBundles/Linux)
  player      the player into --out (default builds/windows or builds/linux next to ExportedProject), its
              StreamingAssets holding only those bundles
  smoke       the player run windowless (-batchmode -nographics -smoketest): the main menu, the Mods menu, the maps,
              a fight, the atlas and the screens it checks, every bundle loaded and no exception; exit 0 only if all pass
  smoke-mods  the smoke test with the project's fixture mods (C#, art, sounds, text, rigs, abilities, effects,
              particles, hooks, battlefields, quests, adventures, bundles) in a throwaway mods folder (-smoketest-mods -mods DIR)
  all         bundles, player, smoke (the default)
The smoke tests start a fresh profile. On Linux it lives in a throwaway config folder. On Windows the player keeps its
saves under AppData\\LocalLow and its settings in the registry (IronhideGameStudio\\Legends Moddable), so a smoke test
runs only where the moddable player has no profile yet (and the profile it made is removed after), unless --profile-ok
says the one there may be written over. The Editor must not have the project open. Exit code 0 on success.
"""
import argparse
import os
import platform
import re
import shutil
import subprocess
import sys
import tempfile

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
PROJECT = os.path.join(ROOT, "ExportedProject")
WINDOWS = platform.system() == "Windows"
UNITY_VERSION = "2020.3.18f1"
COMPANY = "IronhideGameStudio"
PRODUCT = "Legends Moddable"
BUNDLE_COUNT = 8
FIXTURE_MODS = [
    "ModsCSharp/good", "ModsCSharp/uses-good", "ModsAssets/portraits", "ModsExtend/extend", "ModsMap/new-map",
    "ModsBoard/new-board", "ModsBundles/bundled", "ModsEditors/editor-units", "ModsEditors/editor-abilities",
    "ModsEditors/editor-encounters", "ModsEditors/editor-text", "ModsPackages/package-knight", "ModsHooks/hooks",
    "ModsRigs/baked-rig", "ModsRigs/minimal-character", "ModsRigs/minimal-flipbook-character", "ModsFlipbooks/blob",
    "ModsAbilities/minimal-abilities", "ModsEffects/minimal-effects", "ModsParticles/minimal-particles",
    "ModsBattlefields/minimal-battlefield", "ModsQuests/minimal-quest", "ModsAdventures/minimal-adventure",
    "ModsAdventures/example-atlas", "ModsParticleFiles/particle-files",
]


def default_unity():
    """Unity Hub's place for Unity 2020.3.18f1 on this system."""
    if WINDOWS:
        return os.path.join(os.environ.get("ProgramFiles", r"C:\Program Files"), "Unity", "Hub", "Editor", UNITY_VERSION, "Editor", "Unity.exe")
    return os.path.expanduser("~/Unity/Hub/Editor/%s/Editor/Unity" % UNITY_VERSION)


def log_path(name):
    folder = os.path.join(ROOT, "test-output")
    os.makedirs(folder, exist_ok=True)
    return os.path.join(folder, name + ".log")


def unity(unity_exe, method, name, out=None):
    """Runs one of the project's build methods in batch mode; whether it succeeded."""
    log = log_path(name)
    print("Running %s (log: %s)" % (method, log))
    command = [unity_exe, "-batchmode", "-projectPath", PROJECT, "-executeMethod", method, "-logFile", log] + (["-out", os.path.abspath(out)] if out else [])
    code = subprocess.call(command, env=dict(os.environ, DOTNET_SYSTEM_GLOBALIZATION_INVARIANT="1"), stdout=subprocess.DEVNULL, stderr=subprocess.STDOUT)
    if os.path.exists(log):
        with open(log, encoding="utf-8", errors="replace") as f:
            for line in f:
                if re.search(r"PLAYER_BUILD|BUNDLE_PLAN|_FAILED|error CS", line):
                    print("  " + line.rstrip()[:240])
    return code == 0


def default_out():
    return os.path.join(ROOT, "builds", "windows" if WINDOWS else "linux")


def executable(out):
    return os.path.join(out, "legends.exe" if WINDOWS else "legends.x86_64")


def windows_profile():
    """The Windows player's saves folder and settings key, and whether either is there."""
    folder = os.path.join(os.environ.get("USERPROFILE", ""), "AppData", "LocalLow", COMPANY, PRODUCT)
    key = "Software\\%s\\%s" % (COMPANY, PRODUCT)
    import winreg
    try:
        winreg.CloseKey(winreg.OpenKey(winreg.HKEY_CURRENT_USER, key))
        has_key = True
    except OSError:
        has_key = False
    return folder, key, os.path.isdir(folder) or has_key


def remove_windows_profile(folder, key):
    import winreg
    shutil.rmtree(folder, ignore_errors=True)
    try:
        winreg.DeleteKey(winreg.HKEY_CURRENT_USER, key)
    except OSError:
        pass


def smoke(out, extra, name, profile_ok):
    """Runs the built player's smoke test; whether it passed (every step, every bundle, exit 0)."""
    exe = executable(out)
    if not os.path.exists(exe):
        print("SMOKE: no player at %s (build it first: player)" % exe)
        return False
    log = log_path(name)
    if os.path.exists(log):
        os.remove(log)
    env = dict(os.environ)
    profile = None
    if WINDOWS:
        folder, key, there = windows_profile()
        if there and not profile_ok:
            print("SMOKE skipped: the moddable player has a profile on this machine (%s); the smoke test would write over it (--profile-ok to run it anyway)" % folder)
            return True
        profile = None if there else (folder, key)
    else:
        config = tempfile.mkdtemp(prefix="lokr-smoke-")
        env["XDG_CONFIG_HOME"] = config
    print("Smoke test: %s -smoketest%s (log: %s)" % (exe, " " + " ".join(extra) if extra else "", log))
    try:
        code = subprocess.call([exe, "-batchmode", "-nographics", "-smoketest"] + extra + ["-logFile", log], env=env, stdout=subprocess.DEVNULL, stderr=subprocess.STDOUT, timeout=900)
    except subprocess.TimeoutExpired:
        code = -1
        print("SMOKE: the player didn't finish in 15 minutes")
    finally:
        if WINDOWS and profile:
            remove_windows_profile(*profile)
        if not WINDOWS:
            shutil.rmtree(env["XDG_CONFIG_HOME"], ignore_errors=True)
    text = open(log, encoding="utf-8", errors="replace").read() if os.path.exists(log) else ""
    folder = "Windows" if WINDOWS else "Linux"
    bundles = len(re.findall(r"^Loading AssetBundle: .* from: .*StreamingAssets[/\\]AssetBundles[/\\]%s[/\\]" % folder, text, re.M))
    print("SMOKE bundles loaded=%d/%d player exit=%d" % (bundles, BUNDLE_COUNT, code))
    for line in text.splitlines():
        if line.startswith("SMOKETEST") and not line.startswith("SMOKETEST started"):
            print(line[:400])
    return code == 0 and bundles == BUNDLE_COUNT and re.search(r"^SMOKETEST PASS", text, re.M) is not None


def smoke_mods(unity_exe, out, profile_ok):
    """The smoke test with the fixture mods; their asset bundles built first for this system when missing."""
    fixtures = os.path.join(PROJECT, "TestFixtures")
    if not os.path.exists(os.path.join(fixtures, "ModsBundles", "bundled", "bundles", "Windows" if WINDOWS else "Linux", "units.fixture-bundled")):
        if not unity(unity_exe, "ModBundleFixtureBuild.RunWindows" if WINDOWS else "ModBundleFixtureBuild.Run", "mod-bundle-fixtures"):
            return False
    mods = tempfile.mkdtemp(prefix="lokr-smoke-mods-")
    try:
        for fixture in FIXTURE_MODS:
            shutil.copytree(os.path.join(fixtures, *fixture.split("/")), os.path.join(mods, fixture.split("/")[-1]))
        passed = smoke(out, ["-smoketest-mods", "-mods", mods], "player-smoke-mods", profile_ok)
        with open(log_path("player-smoke-mods"), encoding="utf-8", errors="replace") as f:
            for line in f:
                if line.startswith("Mod scripts:"):
                    print(line.rstrip()[:200])
        return passed
    finally:
        shutil.rmtree(mods, ignore_errors=True)


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("step", nargs="?", default="all", choices=["bundles", "player", "smoke", "smoke-mods", "all"])
    parser.add_argument("--unity", default=os.environ.get("UNITY") or default_unity())
    parser.add_argument("--out", default=None)
    parser.add_argument("--profile-ok", action="store_true")
    args = parser.parse_args()
    out = args.out or default_out()
    bundles = lambda: unity(args.unity, "LinuxBundleBuild.BuildWindowsEditor" if WINDOWS else "LinuxBundleBuild.Build", "player-bundles")
    player = lambda: unity(args.unity, "WindowsPlayerBuild.Build" if WINDOWS else "LinuxPlayerBuild.Build", "player-build", out)
    steps = {
        "bundles": [bundles],
        "player": [player],
        "smoke": [lambda: smoke(out, [], "player-smoke", args.profile_ok)],
        "smoke-mods": [lambda: smoke_mods(args.unity, out, args.profile_ok)],
        "all": [bundles, player, lambda: smoke(out, [], "player-smoke", args.profile_ok)],
    }[args.step]
    for step in steps:
        if not step():
            print("PLAYER %s FAILED" % args.step)
            return 1
    print("PLAYER %s OK: %s" % (args.step, executable(out)))
    return 0


if __name__ == "__main__":
    sys.exit(main())
