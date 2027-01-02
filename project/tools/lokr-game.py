#!/usr/bin/env python3
"""Builds the moddable Legends of Kingdom Rush WITHOUT Unity, for players: a separate moddable copy of your own Steam
game that reads mods from its Mods folder and keeps its own saves (docs/release/players.md; the developer notes are
tools/unityless/README.md). Run it from the lokr-mod-studio repository (this file is its builder/lokr-game.py).

It needs Python 3.8+, the .NET SDK 10 or later (free, no account) and an internet connection the first time (it
fetches AssetRipper from its GitHub release, the Roslyn compiler from NuGet, and the builder's data tool's one library,
AssetsTools.NET, through the .NET SDK, each checked by hash). With --tools (what the LoKR Moddable installer passes) its
two .NET tools come prebuilt and the .NET runtime 10 is enough instead of the SDK. Your Steam install is only read, never
changed.

It works in steps, each one done noted in the workspace's game-build-state.json, so a run that stopped goes on from the
step that failed (--from STEP runs again from that one):
  check      the game (found through Steam, or --game), its build, the .NET SDK, AssetRipper, Python, the disk space
  rip        AssetRipper rips your copy of the game, its scripts decompiled (work/rip)
  place      this repository's own files of the game's code and content (work/project)
  apply-rip  the recipe rebuilds the code and content made from the rip alone, each file checked by its SHA-256
  convert    the game's Lua content converted (work/converted)
  apply      the code and content made from the converted content too
  roslyn     the compiler mods' C# is compiled with, fetched from NuGet and checked by hash
  patcher    the builder's data tool built with the .NET SDK (work/patcher), or with --tools the prebuilt one checked
  compile    the game's code compiled with the .NET SDK's C# compiler (with --tools the game's own Roslyn, lokr-csc) against
             your game's own engine and class libraries (work/build: Ironhide.Legends.dll, Ironhide.Legends.Plugins.dll)
  kv         the game's KeyValues content (abilities, units, text tables) converted by that compiled code
  apply-kv   the rest of the content
  copy       the moddable copy made in game/ (your game's files copied but the Steam API library, so it can't reach
             Steam; our code put in, our own asset bundle (lokr-modding: the shader presets, only our work), its
             startup list, the System.Runtime facade mods' C# needs made from your game's netstandard.dll, and
             assemblies named as the project's split ones forwarding to ours, so mods' bundles find their scripts);
             game/Mods is kept
  content    the content (JSON) written into the copy's resources.assets and registered with Unity's resource list, with
             an index of the sprites your game's images bundle keeps only inside sheets, so they are found by name
  generate   what the Unity builder makes from the game's prefabs (the units' animation timelines, the sound group
             index) made by the copy itself from its shipped bundles (a windowless run), and added to its content
  patches    the data patch list applied (unityless/patches/patches.json, then each --patches list)
  identity   the copy's own name (Legends Moddable): its own saves and settings, never the Steam game's or Steam
             Cloud; the moddable-game marker (also given at once by copy, content and generate, so a half-built copy
             never runs as the Steam game); the release it was built from (game/release-version.txt, from the
             repository's builder/release-version.txt), where the game and Mod Studio read it to tell of a newer
             release (a copy built without one never asks)
  studio     Mod Studio (the modding program, mod-studio/packages/com.lokr.studio) compiled against the copy's code and
             put beside the game in the copy: game/lokr-mod-studio.exe with its own data folder (the game's files hard
             linked, its own name LokrModding/LoKR Mod Studio, so its own window title, settings, prefs and log, its
             code, text, theme, the written tutorials and the Examples' art in game/examples); the game itself is
             left as it was
  smoke      the copy run windowless through the game's screens and its test fight (the player smoke test), then Mod
             Studio's start checked (its theme, fonts, sounds and text), each under a throwaway name (Linux: a
             throwaway Proton prefix too), so they leave no saves anywhere; game/Mods is set aside meanwhile (the test
             plays the base game)
  launch     game/Mods made (put mods there), the Play launchers written (play-moddable.cmd | play-moddable.sh), Mod
             Studio's (play-studio.cmd | play-studio.sh), and the shortcuts, LoKR Mod Studio (its own icon) and LoKR
             Moddable (the game; Windows: on the desktop and in the Start menu; Linux: desktop entries in the
             applications menu), noted in game-build-state.json for uninstall; the Steam launch option shown
  tidy       the rip removed (2.5 GB; the next build rips again, in about a minute)

Usage: builder/lokr-game.py [--game DIR] [--steam DIR] [--out DIR] [--sources DIR] [--patches LIST]... [--from STEP] [--until STEP]
                            [--steam-launch-option] [--dev] [--studio DIR | --no-studio] [--no-shortcuts] [--keep-rip]
                            [--assetripper PATH] [--roslyn-from DIR] [--tools DIR] [--profile-ok]
       builder/lokr-game.py steam-launch on|off|status [--dev] [--replace] [--out DIR] [--steam DIR]
       builder/lokr-game.py uninstall [--out DIR] [--steam DIR] [--delete-mods] [--yes]
  --game        the game's folder (holding legends.exe); default: found through Steam's library folders
  --steam       the Steam folder to find the game (and its Proton) through; default: this system's
  --out         the workspace (default: "LoKR Moddable" in your home folder); the copy is <out>/game
  --sources     a reconstructed-project checkout to take the code and content from instead of the recipe (developers;
                in the reconstruction itself the default is its committed files, `git archive HEAD`); placed again
                when its files change
  --patches     another patch list (a JSON file, or a folder of them) applied after the builder's own
  --steam-launch-option  also set Steam's launch option for the game (Steam must be closed; `steam-launch off` undoes it)
  --dev         the launch option starts the copy in developer mode (-dev), so Mod Studio's link to the game works when
                Steam's Play starts it (for modders)
  --studio      Mod Studio's package (mod-studio/packages/com.lokr.studio, or the mod-studio folder holding it); default:
                the repository's mod-studio/, else the one beside the reconstruction
  --no-studio   the copy without Mod Studio
  --no-shortcuts  no shortcuts on the desktop or in the menus (the launchers are written all the same)
  --tools       the builder's .NET tools prebuilt (DIR/patcher/unityless-patcher.dll, DIR/csc/lokr-csc.dll, as the
                installer carries them), run with the .NET runtime 10 instead of building them with the SDK
  steam-launch  sets (on) or removes (off) the launch option that makes Steam's Play start the moddable copy (with
                --dev in developer mode), or shows it and which it is (status); exit 3 when Steam runs (close it first),
                4 when the game has another launch option, which --replace replaces (kept, and put back by off and
                uninstall)
  uninstall     puts Steam's Play back (the launch option off; Steam must be closed), removes the shortcuts the launch
                step made and the workspace's files (the copy, work/, the launchers, the fetched AssetRipper), keeping
                game/Mods unless --delete-mods or it is empty; asks first unless --yes; exit 3 when Steam runs and Play
                must be put back (close it first)
"""
import argparse
import gzip
import hashlib
import json
import os
import platform
import re
import shutil
import struct
import subprocess
import sys
import tarfile
import tempfile
import time

HERE = os.path.dirname(os.path.abspath(__file__))
UNITYLESS = os.path.join(HERE, "unityless")
REPO = os.path.dirname(HERE)
RELEASE = os.path.isfile(os.path.join(REPO, "recipe", "reconstruction.recipe.gz"))
WINDOWS = platform.system() == "Windows"
STEPS = ["check", "rip", "place", "apply-rip", "convert", "apply", "roslyn", "patcher", "compile", "kv", "apply-kv",
         "copy", "content", "generate", "patches", "identity", "studio", "smoke", "launch", "tidy"]
SOURCE_STEPS = ["rip", "place", "apply-rip", "convert", "apply", "roslyn", "kv", "apply-kv"]
APP_ID = "1904860"
GAME_FOLDER = "Legends of Kingdom Rush"
COMPANY = "IronhideGameStudio"
PRODUCT = "Legends Moddable"
SMOKE_PRODUCT = "Legends Moddable Smoke"
SDK_MAJOR = 10
DISK_GB = 6
PREFIXES = ("ExportedProject/Assets/Scripts/", "ExportedProject/Assets/Resources/")
DOORSTOP = ("BepInEx", "winhttp.dll", "doorstop_config.ini", ".doorstop_version", "changelog.txt")
STEAM_API = ("Plugins/x86_64/steam_api64.dll", "Plugins/x86/steam_api.dll")
GENERATE_ARGUMENT = "-lokr-generate"
GENERATE_KINDS_ARGUMENT = "-lokr-generate-kinds"
OWN_BUNDLE = os.path.join("own-bundle", "Windows", "lokr-modding")
GENERATED_PREFIXES = ("ExportedProject/Assets/Resources/simulation/animationtimelines/", "ExportedProject/Assets/Resources/balance/sounds/soundgroups.json")
STUDIO_PACKAGE = "com.lokr.studio"
STUDIO_EXE = "lokr-mod-studio"
STUDIO_COMPANY = "LokrModding"
STUDIO_PRODUCT = "LoKR Mod Studio"
STUDIO_SMOKE_PRODUCT = "LoKR Mod Studio Smoke"
STUDIO_OWN = ("app.info", "globalgamemanagers", "resources.assets", "ScriptingAssemblies.json", "RuntimeInitializeOnLoads.json", "moddable-game.json")
STUDIO_ASSEMBLY = "Lokr.Studio.dll"
STUDIO_EXAMPLES = "Examples~"
STUDIO_OPTION = "-studio"
STUDIO_CHECK_OPTION = "-studio-check"
STUDIO_DESKTOP = "lokr-moddable-studio.desktop"
STUDIO_ICON = os.path.join(UNITYLESS, "studio", "lokr-mod-studio")
GAME_SHORTCUT = "LoKR Moddable"
GAME_DESKTOP = "lokr-moddable-game.desktop"
DEV_OPTION = "-dev"
STEAM_RUNNING = 3
OTHER_OPTION = 4
NET_MAJOR = 10
RELEASE_VERSION = "release-version.txt"
PATCHER_DLL = os.path.join("patcher", "unityless-patcher.dll")
CSC_DLL = os.path.join("csc", "lokr-csc.dll")
WORKSPACE_FILES = ("game", "work", "tools", "game-build-state.json", "play-moddable.cmd", "play-moddable.sh", "steam-launch.sh", "play-studio.cmd",
                   "play-studio.sh", STUDIO_EXE + ".desktop", STUDIO_EXE + ".png", "lokr-moddable.desktop", "lokr-moddable.png", "Mods.kept", "Mods.aside")


def load(name):
    """One of the builder's scripts as a module."""
    import importlib.util
    spec = importlib.util.spec_from_file_location(name.replace("-", "_"), os.path.join(HERE, name + ".py"))
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    return module


UNITY_BUILDER = load("lokr-build")


def read_text(path):
    """A text file's contents (UTF-8, undecodable bytes replaced)."""
    with open(path, encoding="utf-8", errors="replace") as f:
        return f.read()


def icons():
    """The builder's icon tools (unityless/icons.py) as a module."""
    import importlib.util
    spec = importlib.util.spec_from_file_location("unityless_icons", os.path.join(UNITYLESS, "icons.py"))
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    return module


def tool_command(path):
    """How to run one of the builder's .NET tools: a .dll with the .NET runtime (dotnet), anything else directly."""
    return ["dotnet", path] if path.lower().endswith(".dll") else [path]


def sha256_of(path):
    with open(path, "rb") as f:
        return hashlib.sha256(f.read()).hexdigest()


def own_bundle_file(sources=None):
    """Our own asset bundle for the copy (lokr-modding built for Direct3D 11, docs/modding/shader-presets.md):
    LOKR_OWN_BUNDLE when set, else own-bundle/Windows/lokr-modding of --sources, then of the release's project/ or the
    reconstruction; None when there is none."""
    given = os.environ.get("LOKR_OWN_BUNDLE")
    if given:
        return given if os.path.isfile(given) else None
    roots = ([sources] if sources else []) + [os.path.join(REPO, "project") if RELEASE else REPO]
    return next((os.path.join(r, OWN_BUNDLE) for r in roots if os.path.isfile(os.path.join(r, OWN_BUNDLE))), None)


def studio_package(given=None):
    """Mod Studio's package (com.lokr.studio, its Runtime holding Lokr.Studio.asmdef): given (the package, or a mod-studio
    folder holding it in packages/), else the release's mod-studio/packages/com.lokr.studio, else the mod-studio folder
    beside the reconstruction; None when there is none."""
    if given:
        candidates = [given, os.path.join(given, "packages", STUDIO_PACKAGE)]
    else:
        candidates = [os.path.join(REPO, "mod-studio", "packages", STUDIO_PACKAGE), os.path.join(os.path.dirname(REPO), "mod-studio", "packages", STUDIO_PACKAGE)]
    return next((os.path.abspath(c) for c in candidates if os.path.isfile(os.path.join(c, "Runtime", "Lokr.Studio.asmdef"))), None)


def studio_tutorials(package):
    """The written tutorials beside Mod Studio's package (the mod-studio folder's docs/tutorials), or None."""
    folder = os.path.normpath(os.path.join(package, "..", "..", "docs", "tutorials")) if package else None
    return folder if folder and os.path.isdir(folder) else None


def studio_examples(package):
    """The Examples' art beside Mod Studio's package (its Examples~ folder: the Pixel Prototype heroes, PVFX Foundry's
    effects, their CREDITS.md), which Mod Studio reads from examples/ beside it, or None."""
    folder = os.path.join(package, STUDIO_EXAMPLES) if package else None
    return folder if folder and os.path.isfile(os.path.join(folder, "CREDITS.md")) else None


def studio_stamp(package):
    """What Mod Studio in the copy is made from: a hash of its package's Runtime, the written tutorials and the Examples'
    art (each file's path and contents), so the studio step runs again when any of them changes; None without a
    package."""
    if not package:
        return None
    digest = hashlib.sha256()
    if os.path.isfile(STUDIO_ICON + ".ico"):
        with open(STUDIO_ICON + ".ico", "rb") as f:
            digest.update(hashlib.sha256(f.read()).digest())
    for root in [os.path.join(package, "Runtime"), studio_tutorials(package), studio_examples(package)]:
        if not root:
            continue
        for folder, dirs, names in os.walk(root):
            dirs.sort()
            for name in sorted(names):
                if name.endswith(".meta"):
                    continue
                path = os.path.join(folder, name)
                digest.update(os.path.relpath(path, root).replace(os.sep, "/").encode("utf-8") + b"\0")
                with open(path, "rb") as f:
                    digest.update(hashlib.sha256(f.read()).digest())
    return digest.hexdigest()


def sources_stamp(sources):
    """A hash of what --sources puts into a workspace (its scripts, content and Roslyn DLLs, and its own bundle: each
    file's path and contents)."""
    digest = hashlib.sha256()
    for top in ("ExportedProject/Assets/Scripts", "ExportedProject/Assets/Resources", "ExportedProject/Assets/Plugins/Roslyn", OWN_BUNDLE):
        root = os.path.join(sources, top)
        paths = [root] if os.path.isfile(root) else []
        for folder, dirs, names in os.walk(root):
            dirs.sort()
            paths += [os.path.join(folder, n) for n in sorted(names)]
        for path in paths:
            digest.update(os.path.relpath(path, sources).replace(os.sep, "/").encode("utf-8") + b"\0")
            with open(path, "rb") as f:
                digest.update(hashlib.sha256(f.read()).digest())
    return "sources:" + digest.hexdigest()


def link_tree(source, target, own=()):
    """Makes target a tree of hard links to source's files (a copy where the file system can't link), the top-level
    files named in own copied instead (they are written to afterwards, which would change source's through a link);
    (linked, copied) counts."""
    linked = copied = 0
    for folder, dirs, names in os.walk(source):
        relative = os.path.relpath(folder, source)
        os.makedirs(os.path.join(target, relative), exist_ok=True)
        for name in names:
            path = os.path.join(folder, name)
            destination = os.path.normpath(os.path.join(target, relative, name))
            if relative == "." and name in own:
                shutil.copy2(path, destination)
                copied += 1
                continue
            try:
                os.link(path, destination)
                linked += 1
            except OSError:
                shutil.copy2(path, destination)
                copied += 1
    return linked, copied


def steam_roots():
    """The Steam folders this system may have (the client's own, Flatpak's, Snap's; on Windows the registry's)."""
    roots = []
    if WINDOWS:
        try:
            import winreg
            with winreg.OpenKey(winreg.HKEY_CURRENT_USER, r"Software\Valve\Steam") as key:
                roots.append(os.path.normpath(winreg.QueryValueEx(key, "SteamPath")[0]))
        except OSError:
            pass
        roots.append(os.path.join(os.environ.get("ProgramFiles(x86)", r"C:\Program Files (x86)"), "Steam"))
    else:
        home = os.path.expanduser("~")
        roots += [os.path.join(home, ".local/share/Steam"), os.path.join(home, ".steam/steam"), os.path.join(home, ".steam/root"),
                  os.path.join(home, ".var/app/com.valvesoftware.Steam/.local/share/Steam"), os.path.join(home, "snap/steam/common/.local/share/Steam")]
    found = []
    for root in roots:
        if os.path.isdir(os.path.join(root, "steamapps")) and os.path.realpath(root) not in [os.path.realpath(f) for f in found]:
            found.append(root)
    return found


def steam_libraries(root):
    """A Steam folder's library folders (libraryfolders.vdf), its own first."""
    libraries = [root]
    vdf = os.path.join(root, "steamapps", "libraryfolders.vdf")
    if os.path.isfile(vdf):
        for path in re.findall(r'"path"\s+"([^"]*)"', read_text(vdf)):
            path = path.replace("\\\\", "\\")
            if os.path.realpath(path) not in [os.path.realpath(l) for l in libraries]:
                libraries.append(path)
    return libraries


class SteamGame:
    """The Steam install of the game: its folder, its Steam folder and library, its Proton prefix (Linux) and the Proton
    it runs with."""

    def __init__(self, folder, steam=None, library=None):
        self.folder = os.path.abspath(folder)
        self.steam = steam
        self.library = library
        compat = os.path.join(library, "steamapps", "compatdata", APP_ID) if library else None
        self.prefix = compat if compat and os.path.isdir(os.path.join(compat, "pfx")) else None
        self.proton = None
        info = os.path.join(compat, "config_info") if compat else None
        if info and os.path.isfile(info):
            lines = read_text(info).splitlines()
            for line in lines[1:]:
                if "/files/" in line:
                    candidate = line.split("/files/")[0]
                    if os.path.isfile(os.path.join(candidate, "proton")):
                        self.proton = candidate
                        break
        if self.proton is None and steam:
            for name in ("Proton - Experimental", "Proton 10.0", "Proton 9.0"):
                for lib in steam_libraries(steam):
                    candidate = os.path.join(lib, "steamapps", "common", name)
                    if self.proton is None and os.path.isfile(os.path.join(candidate, "proton")):
                        self.proton = candidate

    @staticmethod
    def find(game=None, steam=None):
        """The game at a folder given, else the one Steam's libraries have (the Steam folder given, else this system's);
        None when there is none. A folder given outside them keeps its library (steamapps/common/../..) when it is in one."""
        for root in [steam] if steam else steam_roots():
            for library in steam_libraries(root):
                manifest = os.path.join(library, "steamapps", "appmanifest_%s.acf" % APP_ID)
                installdir = GAME_FOLDER
                if os.path.isfile(manifest):
                    match = re.search(r'"installdir"\s+"([^"]*)"', read_text(manifest))
                    installdir = match.group(1) if match else GAME_FOLDER
                folder = os.path.join(library, "steamapps", "common", installdir)
                if game and os.path.realpath(game) == os.path.realpath(folder) or not game and os.path.isfile(manifest) and os.path.isfile(os.path.join(folder, "legends.exe")):
                    return SteamGame(folder, root, library)
        if game:
            library = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(game))))
            inside = os.path.basename(os.path.dirname(os.path.dirname(os.path.abspath(game)))) == "steamapps"
            return SteamGame(game, steam, library if inside else None)
        return None


def dotnet_runtime():
    """The newest installed .NET runtime's version (Microsoft.NETCore.App) as (major, minor, patch), or None."""
    try:
        listed = subprocess.run(["dotnet", "--list-runtimes"], capture_output=True, text=True, errors="replace").stdout
    except OSError:
        return None
    versions = [tuple(int(p) for p in m.groups()) for m in re.finditer(r"^Microsoft\.NETCore\.App (\d+)\.(\d+)\.(\d+)", listed, re.M)]
    return max(versions) if versions else None


def dotnet_sdk():
    """The newest installed .NET SDK's version as (major, minor, patch), or None."""
    try:
        listed = subprocess.run(["dotnet", "--list-sdks"], capture_output=True, text=True, errors="replace").stdout
    except OSError:
        return None
    versions = [tuple(int(p) for p in m.groups()) for m in re.finditer(r"^(\d+)\.(\d+)\.(\d+)", listed, re.M)]
    return max(versions) if versions else None


def to_windows(path):
    """A Linux path as Wine sees it (Z: drive)."""
    return "Z:" + os.path.abspath(path).replace("/", "\\")


def default_out():
    return os.path.join(os.path.expanduser("~"), "LoKR Moddable")


class GameBuild(UNITY_BUILDER.Build):
    """A no-Unity build into a workspace: the Unity builder's source steps for the code and content only, then the
    compile, the KeyValues conversion and the copy's steps."""

    def __init__(self, args):
        self.args = args
        self.steam_game = SteamGame.find(os.path.abspath(args.game) if args.game else None, os.path.abspath(args.steam) if getattr(args, "steam", None) else None)
        args.game = self.steam_game.folder if self.steam_game else (args.game or "")
        args.out = args.out or default_out()
        args.unity = None
        super().__init__(args)
        self.project = os.path.join(self.work, "project")
        self.build = os.path.join(self.work, "build")
        self.tools = os.path.abspath(args.tools) if getattr(args, "tools", None) else None
        self.patcher = os.path.join(self.tools, PATCHER_DLL) if self.tools else os.path.join(self.work, "patcher", "unityless-patcher" + (".exe" if WINDOWS else ""))
        self.csc = [os.path.join(self.tools, CSC_DLL)] if self.tools else []
        self.copy = os.path.join(self.out, "game")
        self.data = os.path.join(self.copy, "legends_Data")
        self.sources = os.path.abspath(args.sources) if args.sources else None
        self.state_path = os.path.join(self.out, "game-build-state.json")
        self.state = json.loads(read_text(self.state_path)) if os.path.exists(self.state_path) else {"done": []}
        self.studio = None if getattr(args, "no_studio", False) else studio_package(os.path.abspath(args.studio) if getattr(args, "studio", None) else None)
        self.studio_data = os.path.join(self.copy, STUDIO_EXE + "_Data")
        self.studio_exe = os.path.join(self.copy, STUDIO_EXE + ".exe")

    def stamp(self):
        """What the placed code and content were made from: the repository's files (release), the reconstruction's
        commit (in the reconstruction), or for --sources a hash of what is placed from there (placed again when it
        changes)."""
        if self.sources:
            return sources_stamp(self.sources)
        if RELEASE:
            return UNITY_BUILDER.repository_stamp()
        head = subprocess.run(["git", "rev-parse", "HEAD"], cwd=REPO, capture_output=True, text=True, errors="replace").stdout.strip()
        return head or None

    def note(self, step):
        self.state["done"] = [s for s in self.state["done"] if s != step] + [step]
        self.state[step] = time.strftime("%Y-%m-%d %H:%M:%S")
        if step == "place":
            self.state["repository"] = self.stamp()
        if step == "studio":
            self.state["studioFrom"] = studio_stamp(self.studio)
        with open(self.state_path, "w") as f:
            json.dump(self.state, f, indent=1)

    def uses_recipe(self):
        """Whether the code and content come from the recipe (the release) rather than a checkout."""
        return RELEASE and not self.sources

    def scripts(self):
        return os.path.join(self.project, "ExportedProject", "Assets", "Scripts")

    def resources(self):
        return os.path.join(self.project, "ExportedProject", "Assets", "Resources")

    def records(self, stage):
        for record in super().records(stage):
            if record["path"].startswith(PREFIXES):
                yield record

    def run(self, command, log=None, **kwargs):
        """Runs a command; its exit code (its output to work/logs/LOG when given, else shown)."""
        if log:
            os.makedirs(os.path.join(self.work, "logs"), exist_ok=True)
            with open(os.path.join(self.work, "logs", log), "w") as f:
                return subprocess.call(command, stdout=f, stderr=subprocess.STDOUT, **kwargs)
        return subprocess.call(command, **kwargs)

    def patch(self, *args, log=None):
        return self.run(tool_command(self.patcher) + [str(a) for a in args], log)

    def csc_option(self):
        """The --csc option the compile scripts get: the prebuilt lokr-csc with --tools, else none (the SDK's csc)."""
        return ["--csc"] + self.csc if self.csc else []

    def step_check(self):
        problems = []
        if not self.steam_game or not os.path.isfile(os.path.join(self.game, "legends.exe")):
            problems.append("Legends of Kingdom Rush wasn't found in Steam's libraries: install it from Steam, or give its folder (--game)")
        else:
            print("  the game: " + self.game)
            dll = os.path.join(self.game, "legends_Data", "Managed", "Ironhide.Legends.dll")
            digest = sha256_of(dll) if os.path.isfile(dll) else ""
            if digest in UNITY_BUILDER.GAME_BUILDS:
                print("  its build: " + UNITY_BUILDER.GAME_BUILDS[digest])
            elif self.uses_recipe():
                problems.append("the game is a build this repository isn't made for (its Ironhide.Legends.dll is %s; made for %s): a version of this repository for your game's build is needed" % (digest[:16], ", ".join(UNITY_BUILDER.GAME_BUILDS.values())))
            if os.path.realpath(self.out).startswith(os.path.realpath(self.game) + os.sep) or os.path.realpath(self.game).startswith(os.path.realpath(self.out) + os.sep):
                problems.append("the workspace (--out) can't be inside the game's folder, nor hold it")
            if not WINDOWS and not (self.steam_game.proton and self.steam_game.steam):
                print("  note: Steam's Proton wasn't found for the game (start the game once from Steam): the smoke step and play-moddable.sh need it")
        if self.tools:
            runtime = dotnet_runtime()
            missing = [p for p in (self.patcher, self.csc[0]) if not os.path.isfile(p)]
            if missing:
                problems.append("the prebuilt tools aren't all there (--tools): " + ", ".join(missing))
            if runtime is None or runtime[0] < NET_MAJOR:
                problems.append("the .NET runtime %d or later is needed for the prebuilt tools (found %s)" % (NET_MAJOR, ".".join(map(str, runtime)) if runtime else "none"))
            else:
                print("  .NET runtime %s, the prebuilt tools in %s" % (".".join(map(str, runtime)), self.tools))
        else:
            sdk = dotnet_sdk()
            if sdk is None or sdk[0] < SDK_MAJOR:
                problems.append("the .NET SDK %d or later is needed (found %s): install it from https://dotnet.microsoft.com/download (Windows: winget install Microsoft.DotNet.SDK.%d)" % (SDK_MAJOR, ".".join(map(str, sdk)) if sdk else "none", SDK_MAJOR))
            else:
                print("  .NET SDK %s" % ".".join(map(str, sdk)))
        if self.studio:
            print("  Mod Studio: " + self.studio)
        elif self.args.studio and not self.args.no_studio:
            problems.append("no Mod Studio package (%s, with Runtime/Lokr.Studio.asmdef) at %s" % (STUDIO_PACKAGE, self.args.studio))
        elif not self.args.no_studio:
            print("  note: Mod Studio's package (mod-studio/packages/%s) wasn't found: the copy is made without Mod Studio" % STUDIO_PACKAGE)
        if self.uses_recipe() and not os.path.isfile(self.ripper) and not self.explicit_ripper:
            problem = self.fetch_assetripper()
            if problem:
                problems.append(problem)
        if self.uses_recipe() and not os.path.isfile(self.ripper):
            problems.append("no AssetRipper at %s: give --assetripper" % self.ripper)
        if sys.version_info < (3, 8):
            problems.append("Python 3.8 or later is needed")
        os.makedirs(self.out, exist_ok=True)
        free = shutil.disk_usage(self.out).free / 1e9
        if free < DISK_GB:
            problems.append("%.0f GB free where the workspace goes; it needs about %d" % (free, DISK_GB))
        for problem in problems:
            print("  " + problem)
        return not problems

    def step_place(self):
        if os.path.exists(self.project):
            shutil.rmtree(self.project)
        os.makedirs(self.project)
        if self.sources:
            for top in ("ExportedProject/Assets/Scripts", "ExportedProject/Assets/Resources", "ExportedProject/Assets/Plugins/Roslyn"):
                source = os.path.join(self.sources, top)
                if not os.path.isdir(source):
                    print("  %s has no %s" % (self.sources, top))
                    return False
                shutil.copytree(source, os.path.join(self.project, top))
            return True
        if not RELEASE:
            archive = subprocess.run(["git", "archive", "HEAD", "ExportedProject/Assets/Scripts", "ExportedProject/Assets/Resources", "ExportedProject/Assets/Plugins/Roslyn"],
                                     cwd=REPO, capture_output=True)
            if archive.returncode != 0:
                print("  git archive failed: " + archive.stderr.decode(errors="replace"))
                return False
            with tempfile.TemporaryFile() as f:
                f.write(archive.stdout)
                f.seek(0)
                with tarfile.open(fileobj=f) as t:
                    t.extractall(self.project)
            return True
        source = os.path.join(REPO, "project", "ExportedProject")
        for folder, _, names in os.walk(source):
            for name in names:
                path = os.path.join(folder, name)
                relative = os.path.relpath(path, os.path.dirname(source)).replace(os.sep, "/")
                if relative.startswith(PREFIXES) or relative.startswith("ExportedProject/Assets/Plugins/Roslyn/"):
                    target = os.path.join(self.project, relative)
                    os.makedirs(os.path.dirname(target), exist_ok=True)
                    shutil.copy2(path, target)
        return True

    def step_patcher(self):
        if self.tools:
            ran = subprocess.run(tool_command(self.patcher), capture_output=True, text=True, errors="replace")
            if "commands:" not in ran.stdout:
                print("  the prebuilt data tool doesn't run (%s): %s" % (self.patcher, (ran.stdout + ran.stderr).strip()[-300:]))
                return False
            print("  prebuilt: " + self.patcher)
            return True
        target = os.path.dirname(self.patcher)
        if os.path.exists(target):
            shutil.rmtree(target)
        code = self.run(["dotnet", "build", os.path.join(UNITYLESS, "patcher", "patcher.csproj"), "-c", "Release", "--nologo",
                         "--artifacts-path", os.path.join(self.work, "patcher-build"), "-o", target, "-p:RestoreLockedMode=true"], "patcher.log")
        if code != 0 or not os.path.isfile(self.patcher):
            print("  the data tool's build failed (exit %d, work/logs/patcher.log)" % code)
            return False
        return True

    def step_compile(self):
        if os.path.exists(self.build):
            shutil.rmtree(self.build)
        code = self.run([sys.executable, os.path.join(UNITYLESS, "compile.py"), "--game", self.game, "--out", self.build,
                         "--scripts", self.scripts(), "--roslyn", os.path.join(self.project, "ExportedProject", "Assets", "Plugins", "Roslyn")] + self.csc_option())
        return code == 0

    def step_kv(self):
        resources = os.path.join(self.work, "rip", "ExportedProject", "Assets", "Resources")
        converted = os.path.join(self.work, "converted")
        for folder, extra in (("kv", ["--keep-first"]), ("localization", ["--localization"])):
            target = os.path.join(converted, folder)
            if os.path.exists(target):
                shutil.rmtree(target)
            if self.patch("kv", self.build, os.path.join(self.game, "legends_Data", "Managed"), resources, target, *extra) != 0:
                print("  the KeyValues conversion (%s) failed" % folder)
                return False
        return True

    def step_copy(self):
        mods = os.path.join(self.copy, "Mods")
        kept = os.path.join(self.out, "Mods.kept")
        if os.path.isdir(mods):
            if os.path.exists(kept):
                shutil.rmtree(kept)
            os.replace(mods, kept)
        if os.path.exists(self.copy):
            shutil.rmtree(self.copy)
        copy_tree(self.game, self.copy, skip=DOORSTOP + ("Mods",))
        if os.path.isdir(kept):
            os.replace(kept, mods)
        for steam_api in STEAM_API:
            path = os.path.join(self.data, steam_api)
            if os.path.exists(path):
                os.remove(path)
        managed = os.path.join(self.data, "Managed")
        for name in ("Ironhide.Legends.dll", "Ironhide.Legends.Plugins.dll"):
            shutil.copy2(os.path.join(self.build, name), os.path.join(managed, name))
        roslyn = os.path.join(self.project, "ExportedProject", "Assets", "Plugins", "Roslyn")
        for name in sorted(os.listdir(roslyn)):
            if name.endswith(".dll"):
                shutil.copy2(os.path.join(roslyn, name), os.path.join(managed, name))
        bundle = own_bundle_file(self.sources)
        if bundle:
            shutil.copy2(bundle, os.path.join(self.data, "StreamingAssets", "AssetBundles", "Windows", os.path.basename(OWN_BUNDLE)))
        else:
            print("  note: our own bundle (%s) wasn't found: the shader presets are off in the copy" % OWN_BUNDLE)
        if self.patch("facade", os.path.join(managed, "netstandard.dll"), os.path.join(managed, "System.Drawing.dll"), os.path.join(managed, "System.Runtime.dll"), "System.Runtime", "4.1.0.0") != 0:
            return False
        if self.run([sys.executable, os.path.join(UNITYLESS, "facades.py"), "--game", self.game, "--build", self.build, "--patcher", self.patcher, "--copy", self.copy] + self.csc_option()) != 0:
            print("  the split assemblies' forwarders failed (mods' bundles need them)")
            return False
        shipped = os.path.join(self.work, "RuntimeInitializeOnLoads.shipped.json")
        shutil.copy2(os.path.join(self.game, "legends_Data", "RuntimeInitializeOnLoads.json"), shipped)
        if self.patch("rioloads", shipped, os.path.join(self.data, "RuntimeInitializeOnLoads.json"),
                      os.path.join(self.build, "Ironhide.Legends.dll"), os.path.join(self.build, "Ironhide.Legends.Plugins.dll")) != 0:
            return False
        return self.name_copy()

    def name_copy(self):
        """Gives the copy its own name and the moddable-game marker: done as soon as its data is written, so a copy
        never runs as the Steam game (its saves, Steam's services) even when the build stopped half way."""
        if self.patch("identity", self.data, PRODUCT) != 0:
            return False
        return self.patch("marker", self.build, os.path.join(self.data, "Managed"), self.data, "Windows") == 0

    def step_content(self):
        if not self.sprite_sheets():
            return False
        if self.patch("add-text", os.path.join(self.game, "legends_Data"), self.data, self.resources()) != 0:
            return False
        return self.name_copy()

    def sprite_sheets(self):
        """The index of the shipped images bundle's sprites that are only inside a sheet (unityless-patcher sprite-sheets, read
        from the player's own bundle) written into the content (Resources/builtin/spritesheets/images.json), so the game finds them
        by their own name as in the project's rebuilt bundles (ShippedSpriteSheets: Mod Studio's status icons, content checks)."""
        bundle = os.path.join(self.game, "legends_Data", "StreamingAssets", "AssetBundles", "Windows", "images")
        target = os.path.join(self.resources(), "builtin", "spritesheets", "images.json")
        if self.patch("sprite-sheets", bundle, target) != 0:
            print("  the index of the images bundle's sprite sheets can't be made")
            return False
        return True

    def generated_list(self):
        """The Unity builder's list of what it makes from the game itself (builder/generated.json), or None outside the
        release."""
        path = os.path.join(HERE, "generated.json")
        return json.loads(read_text(path)) if os.path.isfile(path) else None

    def set_aside_mods(self):
        mods = os.path.join(self.copy, "Mods")
        aside = os.path.join(self.out, "Mods.aside")
        if os.path.isdir(mods):
            os.replace(mods, aside)

    def put_back_mods(self):
        mods = os.path.join(self.copy, "Mods")
        aside = os.path.join(self.out, "Mods.aside")
        if os.path.isdir(aside):
            os.replace(aside, mods)

    def step_generate(self):
        made = self.generated_list()
        if not self.uses_recipe() or made is None:
            print("  the sources hold them already")
            return True
        target = os.path.join(self.work, "generated")
        if os.path.exists(target):
            shutil.rmtree(target)
        kinds = os.path.join(self.work, "generate-kinds.txt")
        with open(kinds, "w") as f:
            f.write("\n".join(made["timelineKinds"]) + "\n")
        self.set_aside_mods()
        if self.patch("identity", self.data, SMOKE_PRODUCT) != 0:
            return False
        try:
            text = run_headless(self.copy, self.steam_game, os.path.join(self.work, "logs", "generate.log"),
                                [GENERATE_ARGUMENT, to_windows(target) if not WINDOWS else target, GENERATE_KINDS_ARGUMENT, to_windows(kinds) if not WINDOWS else kinds], self.args.profile_ok, 600)
        finally:
            self.patch("identity", self.data, PRODUCT)
            self.put_back_mods()
        line = next((l for l in (text or "").splitlines() if l.startswith("GENERATED")), None)
        print("  " + (line or "the game wrote no GENERATED line (work/logs/generate.log)"))
        groups = re.search(r"soundgroups=(\d+)", line or "")
        if not line or not line.startswith("GENERATED timelines") or "missing=[]" not in line or not groups or int(groups.group(1)) == 0:
            return False
        same = total = 0
        for path, digest in made["files"].items():
            prefix = "ExportedProject/Assets/Resources/"
            if not path.startswith(prefix) or not path.startswith(GENERATED_PREFIXES):
                continue
            total += 1
            made_file = os.path.join(target, path[len(prefix):])
            if not os.path.isfile(made_file):
                print("  not made: " + path)
                return False
            same += sha256_of(made_file) == digest
            destination = os.path.join(self.project, path)
            os.makedirs(os.path.dirname(destination), exist_ok=True)
            shutil.copy2(made_file, destination)
        print("  %d files made from the shipped bundles, %d of them byte for byte as the Unity builder makes them" % (total, same))
        return self.step_content()

    def patch_lists(self):
        """The builder's patch list (unityless/patches/patches.json), then each --patches list (a file, or a folder's
        *.json by name)."""
        lists = [os.path.join(UNITYLESS, "patches", "patches.json")]
        for given in self.args.patches or []:
            given = os.path.abspath(given)
            lists += [os.path.join(given, n) for n in sorted(os.listdir(given)) if n.endswith(".json")] if os.path.isdir(given) else [given]
        return [l for l in lists if os.path.isfile(l)]

    def step_patches(self):
        for path in self.patch_lists():
            if self.patch("apply-patches", path, os.path.join(self.game, "legends_Data"), self.data) != 0:
                print("  the patch list %s can't be applied" % path)
                return False
        return True

    def step_identity(self):
        if not self.name_copy():
            return False
        version = write_release_version(self.copy, release_version())
        print("  its release: %s" % (version or "none named (a build from a checkout): it never asks for a newer one"))
        return True

    def remove_studio(self):
        """Takes Mod Studio out of the copy (its program, data folder, and the written tutorials and the Examples' art
        beside it)."""
        if os.path.isdir(self.studio_data):
            shutil.rmtree(self.studio_data)
        if os.path.exists(self.studio_exe):
            os.remove(self.studio_exe)
        for folder in (os.path.join(self.copy, "docs", "tutorials"), os.path.join(self.copy, "examples")):
            if os.path.isdir(folder):
                shutil.rmtree(folder)

    def step_studio(self):
        self.remove_studio()
        if not self.studio:
            print("  left out (%s)" % ("--no-studio" if self.args.no_studio else "no Mod Studio package"))
            return True
        roslyn = os.path.join(self.project, "ExportedProject", "Assets", "Plugins", "Roslyn")
        if self.run([sys.executable, os.path.join(UNITYLESS, "studio", "compile-studio.py"), "--game", self.game, "--build", self.build,
                     "--studio", self.studio, "--roslyn", roslyn] + self.csc_option()) != 0:
            print("  Mod Studio didn't compile (work/build/Lokr.Studio.log)")
            return False
        linked, copied = link_tree(self.data, self.studio_data, STUDIO_OWN)
        print("  its data folder: %d of the game's files linked, %d copied" % (linked, copied))
        shutil.copy2(os.path.join(self.copy, "legends.exe"), self.studio_exe)
        if os.path.isfile(STUDIO_ICON + ".ico"):
            replaced, total = icons().set_exe_icon(self.studio_exe, STUDIO_ICON + ".ico")
            print("  its icon: %d of the program's %d icon images" % (replaced, total))
        shutil.copy2(os.path.join(self.build, STUDIO_ASSEMBLY), os.path.join(self.studio_data, "Managed", STUDIO_ASSEMBLY))
        listed = os.path.join(self.studio_data, "ScriptingAssemblies.json")
        assemblies = json.loads(read_text(listed))
        if STUDIO_ASSEMBLY not in assemblies["names"]:
            assemblies["names"].append(STUDIO_ASSEMBLY)
            assemblies["types"].append(16)
        with open(listed, "w") as f:
            json.dump(assemblies, f, separators=(",", ":"))
        if self.patch("rioloads", os.path.join(self.work, "RuntimeInitializeOnLoads.shipped.json"), os.path.join(self.studio_data, "RuntimeInitializeOnLoads.json"),
                      os.path.join(self.build, "Ironhide.Legends.dll"), os.path.join(self.build, "Ironhide.Legends.Plugins.dll"), os.path.join(self.build, STUDIO_ASSEMBLY)) != 0:
            return False
        text = os.path.join(self.work, "studio-resources")
        if os.path.exists(text):
            shutil.rmtree(text)
        copy_tree(self.resources(), text)
        resources = os.path.join(self.studio, "Runtime", "Resources")
        for folder, _, names in os.walk(resources):
            for name in names:
                if name.endswith((".json", ".txt", ".bytes")):
                    target = os.path.join(text, os.path.relpath(os.path.join(folder, name), resources))
                    os.makedirs(os.path.dirname(target), exist_ok=True)
                    shutil.copy2(os.path.join(folder, name), target)
        added = self.patch("add-text", os.path.join(self.game, "legends_Data"), self.studio_data, text)
        shutil.rmtree(text, ignore_errors=True)
        if added != 0 or not self.name_studio(STUDIO_PRODUCT):
            return False
        theme = os.path.join(resources, "StudioTheme")
        loose = os.path.join(self.studio_data, "StreamingAssets", "StudioTheme")
        os.makedirs(loose, exist_ok=True)
        for name in sorted(os.listdir(theme)):
            if not name.endswith((".meta", ".json")):
                shutil.copy2(os.path.join(theme, name), os.path.join(loose, name))
        tutorials = studio_tutorials(self.studio)
        if tutorials:
            shutil.copytree(tutorials, os.path.join(self.copy, "docs", "tutorials"))
        else:
            print("  note: no written tutorials beside Mod Studio's package: its Tutorials menu can't open them")
        examples = studio_examples(self.studio)
        if examples:
            shutil.copytree(examples, os.path.join(self.copy, "examples"), ignore=shutil.ignore_patterns("*.meta"))
        else:
            print("  note: no Examples' art in Mod Studio's package: its Start from an Example can't make them")
        print("  Mod Studio: %s (%d theme files, tutorials %s, Examples %s)" % (self.studio_exe, len(os.listdir(loose)), "in" if tutorials else "left out", "in" if examples else "left out"))
        return self.studio_smoke()

    def name_studio(self, product):
        """Gives Mod Studio's data folder its own name (company LokrModding, as the program built with Unity: its own window
        title, settings, prefs and log) and the moddable-game marker."""
        if self.patch("identity", self.studio_data, product, STUDIO_COMPANY) != 0:
            return False
        return self.patch("marker", self.build, os.path.join(self.studio_data, "Managed"), self.studio_data, "Windows") == 0

    def step_smoke(self):
        log = os.path.join(self.work, "logs", "smoke.log")
        os.makedirs(os.path.dirname(log), exist_ok=True)
        self.set_aside_mods()
        if self.patch("identity", self.data, SMOKE_PRODUCT) != 0:
            return False
        try:
            passed = run_smoke(self.copy, self.steam_game, log, ["-smoketest"], self.args.profile_ok)
        finally:
            self.patch("identity", self.data, PRODUCT)
            self.put_back_mods()
        return passed

    def studio_smoke(self):
        """Mod Studio started windowless under a throwaway name (STUDIO_CHECK_OPTION: its theme, fonts, sounds and text
        checked, then it quits); whether it passed (True without Mod Studio in the copy)."""
        if not os.path.isfile(self.studio_exe):
            return True
        log = os.path.join(self.work, "logs", "studio-smoke.log")
        if not self.name_studio(STUDIO_SMOKE_PRODUCT):
            return False
        started = time.time()
        try:
            text = run_headless(self.copy, self.steam_game, log, [STUDIO_OPTION, STUDIO_CHECK_OPTION], self.args.profile_ok, 300,
                                exe=STUDIO_EXE + ".exe", company=STUDIO_COMPANY, product=STUDIO_SMOKE_PRODUCT)
        finally:
            self.name_studio(STUDIO_PRODUCT)
        line = next((l for l in (text or "").splitlines() if l.startswith("STUDIO_CHECK ")), None)
        print("  Mod Studio: %s in %d s (log %s)" % (line or "no STUDIO_CHECK line", time.time() - started, log))
        return bool(line and line.startswith("STUDIO_CHECK PASS"))

    def step_launch(self):
        os.makedirs(os.path.join(self.copy, "Mods"), exist_ok=True)
        write_launchers(self.out, self.copy, self.steam_game)
        option = launch_option(self.out, self.copy, self.args.dev)
        print("  Play the moddable copy: %s" % (os.path.join(self.out, "play-moddable.cmd") if WINDOWS else os.path.join(self.out, "play-moddable.sh")))
        print("  or from Steam: set the game's launch option (Steam > the game > Properties > Launch Options) to")
        print("    " + option)
        print("  (builder/lokr-game.py steam-launch on%s does it for you with Steam closed; clear it to play the original game again)" % (" --dev" if self.args.dev else ""))
        if not self.args.dev:
            print("  modders: with --dev (steam-launch on --dev) Play starts it in developer mode, so Mod Studio's link connects")
        shortcuts = []
        if not WINDOWS:
            write_game_desktop_entry(self.out, self.copy)
        if not self.args.no_shortcuts:
            shortcuts += make_game_shortcuts(self.out, self.copy)
        if os.path.isfile(self.studio_exe):
            launcher = write_studio_launchers(self.out, self.copy, self.steam_game)
            print("  Mod Studio: %s" % launcher)
            if not self.args.no_shortcuts:
                shortcuts += make_studio_shortcuts(self.out, self.copy)
        else:
            for name in ("play-studio.cmd", "play-studio.sh", STUDIO_EXE + ".desktop", STUDIO_EXE + ".png"):
                if os.path.exists(os.path.join(self.out, name)):
                    os.remove(os.path.join(self.out, name))
        for shortcut in shortcuts:
            print("    shortcut: " + shortcut)
        self.state["shortcuts"] = sorted(set(self.state.get("shortcuts", []) + shortcuts))
        if self.args.steam_launch_option:
            return set_launch_option(self.steam_game.steam if self.steam_game else None, option, True) is True
        return True

    def step_tidy(self):
        rip = os.path.join(self.work, "rip")
        if self.args.keep_rip or not os.path.isdir(rip):
            return True
        shutil.rmtree(rip)
        return True


def release_version(folder=None):
    """The release this builder came with (the release-version.txt in its folder, or folder: its first line,
    MAJOR.MINOR.PATCH, which the exporter writes from the changelog), or None (a builder run from a checkout, or a file
    that isn't a version)."""
    path = os.path.join(folder or HERE, RELEASE_VERSION)
    lines = read_text(path).strip().splitlines() if os.path.isfile(path) else []
    first = lines[0].strip() if lines else ""
    return first if re.fullmatch(r"\d+\.\d+\.\d+", first) else None


def write_release_version(copy, version):
    """Puts the release beside the copy's programs (game/release-version.txt), where the game and Mod Studio read it to
    tell of a newer release; without one, takes away any an older build left. The version written, or None."""
    path = os.path.join(copy, RELEASE_VERSION)
    if version is None:
        if os.path.exists(path):
            os.remove(path)
        return None
    with open(path, "w") as f:
        f.write(version + "\n")
    return version


def copy_tree(source, target, skip=()):
    """Copies a folder (copy-on-write where the file system can), leaving out the top-level names in skip."""
    os.makedirs(target)
    for name in sorted(os.listdir(source)):
        if name in skip:
            continue
        path = os.path.join(source, name)
        destination = os.path.join(target, name)
        if os.path.isdir(path) and not os.path.islink(path):
            if not WINDOWS:
                if subprocess.call(["cp", "-a", "--reflink=auto", path, destination]) == 0:
                    continue
            shutil.copytree(path, destination)
        else:
            shutil.copy2(path, destination)


def proton_environment(steam_game, prefix):
    """The environment Proton runs the copy with outside Steam: the Steam client's folder and the prefix; no app id, so
    Proton's Steam shim doesn't tell a running Steam client that the game started (the copy never uses Steam)."""
    env = {k: v for k, v in os.environ.items() if k not in ("SteamAppId", "SteamGameId", "SteamOverlayGameId")}
    env.update({"STEAM_COMPAT_CLIENT_INSTALL_PATH": steam_game.steam, "STEAM_COMPAT_DATA_PATH": prefix})
    return env


def run_headless(copy, steam_game, log, args, profile_ok, seconds=900, exe="legends.exe", company=COMPANY, product=SMOKE_PRODUCT):
    """Runs the copy's program exe (the game, or Mod Studio) windowless and silent until it quits (Windows directly; Linux
    through Proton in a fresh throwaway prefix), named product (company's) by the caller so it writes no profile of the
    player's (on Windows that profile is removed after); its log's text, or None when it couldn't run."""
    if os.path.exists(log):
        os.remove(log)
    exe = os.path.join(copy, exe)
    if WINDOWS:
        local = os.path.join(os.environ.get("USERPROFILE", ""), "AppData", "LocalLow", company, product)
        if os.path.isdir(local) and not profile_ok:
            print("  a profile of the builder's test runs is there already (%s): remove it, or give --profile-ok" % local)
            return None
        try:
            subprocess.run([exe, "-logFile", log, "-batchmode", "-nographics"] + args, timeout=seconds)
        except subprocess.TimeoutExpired:
            print("  the program didn't finish in %d s" % seconds)
        shutil.rmtree(local, ignore_errors=True)
        subprocess.call(["reg", "delete", "HKCU\\Software\\%s\\%s" % (company, product), "/f"], stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
    else:
        if not steam_game or not steam_game.proton or not steam_game.steam:
            print("  Steam's Proton wasn't found for the game (start it once from Steam first)")
            return None
        prefix = tempfile.mkdtemp(prefix="lokr-game-prefix.")
        env = proton_environment(steam_game, prefix)
        env.update({"PULSE_SERVER": "unix:/nonexistent", "WINEDLLOVERRIDES": "winealsa.drv=d;wineoss.drv=d;winepulse.drv=d", "PROTON_USE_WINED3D": "1"})
        env.pop("WAYLAND_DISPLAY", None)
        try:
            process = subprocess.Popen([os.path.join(steam_game.proton, "proton"), "run", exe, "-logFile", to_windows(log), "-batchmode", "-nographics"] + args,
                                       cwd=copy, env=env, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL, start_new_session=True)
            try:
                process.wait(seconds)
            except subprocess.TimeoutExpired:
                print("  the program didn't finish in %d s" % seconds)
                os.killpg(process.pid, 9)
            subprocess.call([os.path.join(steam_game.proton, "files", "bin", "wineserver"), "-k"], env=dict(env, WINEPREFIX=os.path.join(prefix, "pfx")),
                            stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
        finally:
            time.sleep(2)
            shutil.rmtree(prefix, ignore_errors=True)
    return read_text(log) if os.path.isfile(log) else ""


def run_smoke(copy, steam_game, log, args, profile_ok, seconds=900):
    """Runs the copy's smoke test (run_headless); whether it passed (its log's SMOKETEST PASS)."""
    started = time.time()
    text = run_headless(copy, steam_game, log, args, profile_ok, seconds)
    if text is None:
        return False
    steps = [line.split("SMOKETEST ", 1)[1].strip() for line in text.splitlines() if line.startswith("SMOKETEST ")]
    summary = next((s for s in reversed(steps) if s.startswith(("PASS", "FAIL"))), None)
    print("  smoke test: %s in %d s (log %s)" % (summary or "no result", time.time() - started, log))
    return bool(summary and summary.startswith("PASS"))


def write_launchers(out, copy, steam_game):
    """Writes the Play launchers: play-moddable.cmd on Windows; on Linux play-moddable.sh (the copy through the game's
    Proton, in the game's own prefix, where it keeps its own saves) and steam-launch.sh (Steam's launch option: the
    command Steam gives, with the game's legends.exe swapped for the copy's)."""
    exe = os.path.join(copy, "legends.exe")
    if WINDOWS:
        write_cmd(os.path.join(out, "play-moddable.cmd"), copy, exe)
        return
    play = write_proton_script(os.path.join(out, "play-moddable.sh"), copy, exe, steam_game,
                               "Plays the moddable copy of Legends of Kingdom Rush through Steam's Proton, in the game's own Proton prefix\n"
                               "# (the copy keeps its saves apart from the game's: %s/%s). Arguments go to the game (e.g. -mods FOLDER, -dev)." % (COMPANY, PRODUCT))
    wrapper = os.path.join(out, "steam-launch.sh")
    with open(wrapper, "w") as f:
        f.write("#!/bin/bash\n# Steam's launch option for Legends of Kingdom Rush (%s %%command%%): runs the command Steam gives with the game's\n"
                "# legends.exe swapped for the moddable copy's, and Proton's waitforexitandrun before it made run, so Play starts the\n"
                "# copy while Mod Studio runs in the same prefix (waitforexitandrun waits for every program there to end first).\n"
                "# Clear the launch option to play the original game again.\n" % quote(wrapper))
        f.write("copy=%s\nargs=()\nswapped=\nfor a in \"$@\"; do\n"
                "\tif [ -z \"$swapped\" ] && [ \"${a##*/}\" = legends.exe ]; then\n"
                "\t\tlast=$((${#args[@]} - 1))\n"
                "\t\t[ $last -ge 0 ] && [ \"${args[$last]}\" = waitforexitandrun ] && args[$last]=run\n"
                "\t\targs+=(\"$copy\"); swapped=1\n"
                "\telse args+=(\"$a\"); fi\n"
                "done\n[ -n \"$swapped\" ] || echo \"steam-launch.sh: no legends.exe in Steam's command; starting it unchanged\" >&2\n"
                "cd %s && exec \"${args[@]}\"\n" % (quote(exe), quote(copy)))
    for path in (play, wrapper):
        os.chmod(path, 0o755)


def write_cmd(path, copy, exe):
    """A Windows launcher: starts exe from the copy's folder, passing its arguments on."""
    with open(path, "w") as f:
        f.write('@echo off\r\nstart "" /d "%s" "%s" %%*\r\n' % (copy, exe))
    return path


def write_proton_script(path, copy, exe, steam_game, about):
    """A Linux launcher (about: its comment's text): exe through the game's Proton, in the game's own prefix, from the
    copy's folder, passing its arguments on."""
    prefix = steam_game.prefix or (os.path.join(steam_game.library, "steamapps", "compatdata", APP_ID) if steam_game.library else "") if steam_game else ""
    with open(path, "w") as f:
        f.write("#!/bin/bash\n# %s\n" % about)
        f.write('unset SteamAppId SteamGameId SteamOverlayGameId\nexport STEAM_COMPAT_CLIENT_INSTALL_PATH=%s STEAM_COMPAT_DATA_PATH=%s\n'
                % (quote(steam_game.steam if steam_game and steam_game.steam else ""), quote(prefix)))
        f.write('cd %s && exec %s run %s "$@"\n' % (quote(copy), quote(os.path.join(steam_game.proton, "proton") if steam_game and steam_game.proton else "proton"), quote(exe)))
    os.chmod(path, 0o755)
    return path


def write_studio_launchers(out, copy, steam_game):
    """Writes Mod Studio's launcher beside the game's (play-studio.cmd on Windows; on Linux play-studio.sh, Mod Studio
    through the game's Proton in the game's prefix, and lokr-mod-studio.desktop, the desktop's entry for it); the
    launcher's path."""
    exe = os.path.join(copy, STUDIO_EXE + ".exe")
    if WINDOWS:
        return write_cmd(os.path.join(out, "play-studio.cmd"), copy, exe)
    play = write_proton_script(os.path.join(out, "play-studio.sh"), copy, exe, steam_game,
                               "Starts LoKR Mod Studio, the moddable copy's modding program, through Steam's Proton, in the game's own Proton\n"
                               "# prefix (Mod Studio keeps its settings apart from the game's: %s/%s). Arguments go to Mod Studio." % (STUDIO_COMPANY, STUDIO_PRODUCT))
    icon = "applications-graphics"
    if os.path.isfile(STUDIO_ICON + ".png"):
        icon = os.path.join(out, STUDIO_EXE + ".png")
        shutil.copy2(STUDIO_ICON + ".png", icon)
    with open(os.path.join(out, STUDIO_EXE + ".desktop"), "w") as f:
        f.write(desktop_entry(play, out, STUDIO_PRODUCT, "Make mods for Legends of Kingdom Rush (the moddable copy's modding program)", icon, "Development;"))
    os.chmod(os.path.join(out, STUDIO_EXE + ".desktop"), 0o755)
    return play


def write_game_desktop_entry(out, copy):
    """The moddable copy's desktop entry (Linux: lokr-moddable.desktop starting play-moddable.sh, with the game's own icon
    read out of its legends.exe as lokr-moddable.png); its path."""
    icon = "applications-games"
    try:
        made = icons().exe_icon_png(os.path.join(copy, "legends.exe"), 256)
    except (OSError, ValueError, struct.error):
        made = None
    if made:
        icon = os.path.join(out, "lokr-moddable.png")
        with open(icon, "wb") as f:
            f.write(made)
    path = os.path.join(out, "lokr-moddable.desktop")
    with open(path, "w") as f:
        f.write(desktop_entry(os.path.join(out, "play-moddable.sh"), out, GAME_SHORTCUT, "Legends of Kingdom Rush with mods (the moddable copy)", icon, "Game;"))
    os.chmod(path, 0o755)
    return path


def desktop_entry(launcher, folder, name=STUDIO_PRODUCT, comment="", icon="applications-graphics", categories="Development;"):
    """A desktop entry (freedesktop.org) named name, starting a launcher from folder."""
    escaped = launcher.replace("\\", "\\\\\\\\").replace('"', '\\"').replace("`", "\\`").replace("$", "\\$")
    return ("[Desktop Entry]\nType=Application\nName=%s\nComment=%s\n"
            'Exec="%s"\nPath=%s\nIcon=%s\nTerminal=false\nCategories=%s\n' % (name, comment, escaped.replace("%", "%%"), folder.replace("\\", "\\\\"), icon, categories))


def applications_folder():
    """The desktop's applications menu folder ($XDG_DATA_HOME/applications)."""
    return os.path.join(os.environ.get("XDG_DATA_HOME") or os.path.join(os.path.expanduser("~"), ".local", "share"), "applications")


def make_shortcuts(name, exe, folder, description, entry, menu_name, launcher):
    """Shortcuts named name (Windows: on the desktop and in the Start menu, made by PowerShell, starting exe from folder;
    Linux: the desktop entry entry copied into the applications menu as menu_name); the shortcuts made (launcher is
    named when they can't be)."""
    if WINDOWS:
        script = ("$shell = New-Object -ComObject WScript.Shell; "
                  "foreach ($folder in @([Environment]::GetFolderPath('Desktop'), [Environment]::GetFolderPath('Programs'))) { "
                  "if (-not $folder) { continue }; $path = Join-Path $folder ($env:LOKR_SHORTCUT_NAME + '.lnk'); "
                  "$link = $shell.CreateShortcut($path); $link.TargetPath = $env:LOKR_SHORTCUT_EXE; $link.WorkingDirectory = $env:LOKR_SHORTCUT_FOLDER; "
                  "$link.IconLocation = $env:LOKR_SHORTCUT_EXE + ',0'; $link.Description = $env:LOKR_SHORTCUT_ABOUT; $link.Save(); Write-Output $path }")
        try:
            made = subprocess.run(["powershell", "-NoProfile", "-NonInteractive", "-ExecutionPolicy", "Bypass", "-Command", script], capture_output=True, text=True, errors="replace",
                                  env=dict(os.environ, LOKR_SHORTCUT_EXE=exe, LOKR_SHORTCUT_FOLDER=folder, LOKR_SHORTCUT_NAME=name, LOKR_SHORTCUT_ABOUT=description))
        except OSError as error:
            print("  the %s shortcuts weren't made (PowerShell: %s): start it with %s" % (name, error, launcher))
            return []
        if made.returncode != 0:
            print("  the %s shortcuts weren't made (PowerShell: %s): start it with %s" % (name, (made.stderr.strip().splitlines() or ["exit %d" % made.returncode])[-1], launcher))
        return [line.strip() for line in made.stdout.splitlines() if line.strip().endswith(".lnk")]
    applications = applications_folder()
    try:
        os.makedirs(applications, exist_ok=True)
        target = os.path.join(applications, menu_name)
        shutil.copy2(entry, target)
    except OSError as error:
        print("  the %s menu entry wasn't made (%s): start it with %s" % (name, error, launcher))
        return []
    return [target]


def make_studio_shortcuts(out, copy):
    """Mod Studio's shortcuts (Windows: LoKR Mod Studio on the desktop and in the Start menu, with its own icon, made by
    PowerShell; Linux: its desktop entry in the applications menu, $XDG_DATA_HOME/applications); the shortcuts made."""
    return make_shortcuts(STUDIO_PRODUCT, os.path.join(copy, STUDIO_EXE + ".exe"), copy, "Make mods for Legends of Kingdom Rush",
                          os.path.join(out, STUDIO_EXE + ".desktop"), STUDIO_DESKTOP, "play-studio.cmd" if WINDOWS else "play-studio.sh")


def make_game_shortcuts(out, copy):
    """The moddable copy's shortcuts (LoKR Moddable: Windows, its legends.exe on the desktop and in the Start menu; Linux,
    lokr-moddable.desktop in the applications menu); the shortcuts made."""
    return make_shortcuts(GAME_SHORTCUT, os.path.join(copy, "legends.exe"), copy, "Legends of Kingdom Rush with mods (the moddable copy)",
                          os.path.join(out, "lokr-moddable.desktop"), GAME_DESKTOP, "play-moddable.cmd" if WINDOWS else "play-moddable.sh")


def remove_shortcuts(out, recorded):
    """Removes the shortcuts a build made: those it noted (recorded), and the known ones that start something in out (a
    workspace from before they were noted); the ones removed."""
    removed = []
    for path in recorded:
        if os.path.isfile(path):
            os.remove(path)
            removed.append(path)
    if WINDOWS:
        script = ("$shell = New-Object -ComObject WScript.Shell; "
                  "foreach ($folder in @([Environment]::GetFolderPath('Desktop'), [Environment]::GetFolderPath('Programs'))) { "
                  "foreach ($name in $env:LOKR_SHORTCUT_NAMES.Split('|')) { $path = Join-Path $folder ($name + '.lnk'); "
                  "if ((Test-Path $path) -and $shell.CreateShortcut($path).TargetPath.StartsWith($env:LOKR_SHORTCUT_OUT, 'OrdinalIgnoreCase')) { Remove-Item $path; Write-Output $path } } }")
        try:
            ran = subprocess.run(["powershell", "-NoProfile", "-NonInteractive", "-ExecutionPolicy", "Bypass", "-Command", script], capture_output=True, text=True, errors="replace",
                                 env=dict(os.environ, LOKR_SHORTCUT_NAMES="%s|%s" % (STUDIO_PRODUCT, GAME_SHORTCUT), LOKR_SHORTCUT_OUT=os.path.join(out, "")))
            removed += [line.strip() for line in ran.stdout.splitlines() if line.strip().endswith(".lnk")]
        except OSError:
            pass
        return removed
    for name in (STUDIO_DESKTOP, GAME_DESKTOP):
        path = os.path.join(applications_folder(), name)
        if os.path.isfile(path) and os.path.join(out, "") in read_text(path):
            os.remove(path)
            removed.append(path)
    return removed


def quote(text):
    return "'" + text.replace("'", "'\\''") + "'"


def launch_option(out, copy, dev=False):
    """The launch option that makes Steam's Play start the copy (with dev, in developer mode: -dev after Steam's command,
    so the copy gets it on Windows and Linux alike)."""
    if WINDOWS:
        option = '"%s" %%command%%' % os.path.join(copy, "legends.exe")
    else:
        option = '"%s" %%command%%' % os.path.join(out, "steam-launch.sh")
    return option + " " + DEV_OPTION if dev else option


def steam_process_names():
    """The process names that mean Steam runs: steam.exe on Windows, steam and steamwebhelper on Linux, or the
    comma-separated LOKR_STEAM_PROCESS_NAMES (tests, whose made-up Steam must not wait for this machine's own)."""
    given = os.environ.get("LOKR_STEAM_PROCESS_NAMES")
    if given is not None:
        return [n.strip() for n in given.split(",") if n.strip()]
    return ["steam.exe"] if WINDOWS else ["steam", "steamwebhelper"]


def steam_running():
    """Whether the Steam client runs (it writes its config back when it quits, over an edit); tasklist's words are in the
    system's language and code page (German's "ausgeführt" isn't UTF-8), so its output is read as CSV with bad bytes replaced."""
    names = steam_process_names()
    if WINDOWS:
        for name in names:
            listed = subprocess.run(["tasklist", "/FI", "IMAGENAME eq %s" % name, "/FO", "CSV", "/NH"], capture_output=True, text=True, errors="replace").stdout or ""
            if '"%s"' % name.lower() in listed.lower():
                return True
        return False
    for pid in os.listdir("/proc"):
        if pid.isdigit():
            try:
                if read_text("/proc/%s/comm" % pid).strip() in names:
                    return True
            except OSError:
                pass
    return False


def localconfigs(steam):
    """Each Steam user's localconfig.vdf (where launch options live) in a Steam folder."""
    userdata = os.path.join(steam, "userdata")
    found = []
    for user in sorted(os.listdir(userdata)) if os.path.isdir(userdata) else []:
        path = os.path.join(userdata, user, "config", "localconfig.vdf")
        if user.isdigit() and user != "0" and os.path.isfile(path):
            found.append(path)
    return found


def vdf_block(text, start, name):
    """The span (open brace, close brace) of the block "name" directly inside the block opening at start, or None."""
    depth = 0
    i = start + 1
    token = re.compile(r'"((?:[^"\\]|\\.)*)"|([{}])')
    last = None
    for match in token.finditer(text, i):
        if match.group(2) == "{":
            if depth == 0 and last is not None and last.lower() == name.lower():
                close = vdf_close(text, match.start())
                return match.start(), close
            depth += 1
            last = None
        elif match.group(2) == "}":
            if depth == 0:
                return None
            depth -= 1
            last = None
        else:
            last = match.group(1)
    return None


def vdf_close(text, open_at):
    """The index of the brace closing the block that opens at open_at."""
    depth = 0
    for match in re.compile(r'"(?:[^"\\]|\\.)*"|([{}])').finditer(text, open_at):
        if match.group(1) == "{":
            depth += 1
        elif match.group(1) == "}":
            depth -= 1
            if depth == 0:
                return match.start()
    raise ValueError("unbalanced braces")


def line_start(text, at):
    """Where a new block goes before the brace at at: the start of its line when only indentation precedes it there."""
    start = text.rfind("\n", 0, at) + 1
    return start if text[start:at].strip() == "" else at


def vdf_escape(text):
    return text.replace("\\", "\\\\").replace('"', '\\"')


def edit_launch_option(text, option):
    """localconfig.vdf's text with the game's LaunchOptions set to option (None: removed), only that line changed (or
    added, with the game's block when it has none); raises ValueError on a file it doesn't understand."""
    root = text.find("{")
    if root < 0:
        raise ValueError("no root block")
    at = root
    for name in ("Software", "Valve", "Steam", "apps"):
        span = vdf_block(text, at, name)
        if span is None:
            if name != "apps":
                raise ValueError("no %s block" % name)
            if option is None:
                return text
            close = line_start(text, vdf_close(text, at))
            indent = "\t" * 4
            text = text[:close] + '%s"apps"\n%s{\n%s}\n' % (indent, indent, indent) + text[close:]
            span = vdf_block(text, at, name)
        at = span[0]
    game = vdf_block(text, at, APP_ID)
    if game is None:
        if option is None:
            return text
        close = line_start(text, vdf_close(text, at))
        indent = "\t" * 5
        text = text[:close] + '%s"%s"\n%s{\n%s}\n' % (indent, APP_ID, indent, indent) + text[close:]
        game = vdf_block(text, at, APP_ID)
    body = text[game[0] + 1:game[1]]
    line = re.search(r'^[ \t]*"LaunchOptions"[ \t]+"(?:[^"\\]|\\.)*"[ \t]*\r?\n?', body, re.M | re.I)
    indent = re.match(r"[ \t]*", text[text.rfind("\n", 0, game[0]) + 1:]).group(0) + "\t"
    new = "" if option is None else '%s"LaunchOptions"\t\t"%s"\n' % (indent, vdf_escape(option))
    if line:
        body = body[:line.start()] + new + body[line.end():]
    else:
        body = "\n" + new + body.lstrip("\n") if body.strip() == "" else body.rstrip("\t") + new + indent[:-1]
    return text[:game[0] + 1] + body + text[game[1]:]


def game_block(text):
    """The span of the game's block in localconfig.vdf (UserLocalConfigStore/Software/Valve/Steam/apps/<app id>), or None."""
    at = text.find("{")
    for name in ("Software", "Valve", "Steam", "apps", APP_ID):
        span = vdf_block(text, at, name) if at >= 0 else None
        if span is None:
            return None
        at = span[0]
    return span


def current_launch_option(text):
    """The game's launch option in localconfig.vdf's text, or None."""
    span = game_block(text)
    if span is None:
        return None
    body = text[span[0] + 1:span[1]]
    depth = 0
    last = None
    for match in re.finditer(r'"((?:[^"\\]|\\.)*)"|([{}])', body):
        if match.group(2):
            depth += 1 if match.group(2) == "{" else -1
            last = None
        elif depth == 0:
            if last is not None and last.lower() == "launchoptions":
                return match.group(1).replace('\\"', '"').replace("\\\\", "\\")
            last = match.group(1) if last is None else None
    return None


def without_dev(option):
    """A launch option without the developer-mode argument this builder adds at its end."""
    return option[:-len(DEV_OPTION) - 1] if option.endswith(" " + DEV_OPTION) else option


def ours(before, option):
    """Whether a launch option is the one this builder sets (for any workspace, in developer mode or not)."""
    return without_dev(before) == without_dev(option) or "steam-launch.sh" in before or "lokr" in before.lower()


def describe_launch_option(current, option):
    """What a game's launch option is, in words: none, the moddable copy's (in developer mode or not), or another."""
    if not current:
        return "no launch option: Play starts the Steam game"
    if not ours(current, option):
        return "another launch option, not this builder's"
    return "the moddable copy%s" % (", in developer mode (-dev: Mod Studio's link connects)" if current.endswith(" " + DEV_OPTION) else " (not in developer mode)")


def set_launch_option(steam, option, on, replace=False, saved=None):
    """Sets (on) or removes the game's launch option in each Steam user's localconfig.vdf, Steam closed; the previous
    file kept beside it (localconfig.vdf.lokr-backup). Another launch option (not this builder's) is left as it is and
    said, OTHER_OPTION returned, unless replace: then it is kept in saved (localconfig.vdf's path: the option) and
    replaced, and removing ours later puts it back. True when done; None when Steam runs and something would change
    (nothing is written then); False when it can't."""
    if not steam:
        print("  Steam's folder wasn't found (give --steam)")
        return False
    configs = localconfigs(steam)
    if not configs:
        print("  no Steam user's settings in %s (sign in to Steam once first)" % steam)
        return False
    saved = {} if saved is None else saved
    changes = []
    others = []
    for path in configs:
        text = read_text(path)
        before = current_launch_option(text)
        if on:
            if before and not ours(before, option):
                if not replace:
                    others.append((path, before))
                    continue
                saved[path] = before
            target = option
        else:
            if not before or not ours(before, option):
                continue
            target = saved.pop(path, None)
        changed = edit_launch_option(text, target)
        if changed == text:
            print("  %s: already %s" % (path, "set" if on else "clear"))
            continue
        changes.append((path, changed, target, before))
    if changes and steam_running():
        print("  Steam is running: quit Steam (Steam > Exit), then run this again; it writes its settings back when it quits")
        return None
    for path, changed, target, before in changes:
        shutil.copy2(path, path + ".lokr-backup")
        with open(path + ".lokr-tmp", "w", encoding="utf-8", newline="") as f:
            f.write(changed)
        os.replace(path + ".lokr-tmp", path)
        if on:
            print("  %s: launch option set to %s%s" % (path, option, " (the game's own, %s, kept to be put back)" % before if before and not ours(before, option) else ""))
        else:
            print("  %s: launch option %s" % (path, "put back to the game's own, " + target if target else "removed"))
    for path, before in others:
        print("  %s: the game has another launch option (%s): not changed (--replace replaces it, to be put back later)" % (path, before))
    return OTHER_OPTION if others else True


def steam_launch(args):
    """The steam-launch command: on, off or status."""
    game = SteamGame.find(os.path.abspath(args.game) if args.game else None, os.path.abspath(args.steam) if args.steam else None)
    steam = os.path.abspath(args.steam) if args.steam else game.steam if game else None
    out = os.path.abspath(args.out or default_out())
    option = launch_option(out, os.path.join(out, "game"), args.dev)
    if args.action == "status":
        for path in localconfigs(steam) if steam else []:
            current = current_launch_option(read_text(path))
            print("%s: %s" % (path, current or "(no launch option)"))
            print("  " + describe_launch_option(current, option))
        print("the moddable copy's launch option: " + launch_option(out, os.path.join(out, "game")))
        print("  in developer mode (steam-launch on --dev): " + launch_option(out, os.path.join(out, "game"), True))
        return 0
    if args.action == "on" and not os.path.isfile(os.path.join(out, "game", "legends.exe")):
        print("no moddable copy in %s: build it first" % out)
        return 1
    state_path = os.path.join(out, "game-build-state.json")
    state = json.loads(read_text(state_path)) if os.path.isfile(state_path) else None
    saved = dict(state.get("launchOptionsBefore", {})) if state else {}
    done = set_launch_option(steam, option, args.action == "on", args.replace, saved)
    if done and state is not None and saved != state.get("launchOptionsBefore", {}):
        state["launchOptionsBefore"] = saved
        with open(state_path, "w") as f:
            json.dump(state, f, indent=1)
    return STEAM_RUNNING if done is None else OTHER_OPTION if done == OTHER_OPTION else 0 if done else 1


def clear_launch_option(steam, out, saved=None):
    """Removes the game's launch option in each Steam user's localconfig.vdf where it starts this workspace's copy (an
    option of another workspace, or not this builder's, is left; one it replaced, in saved, is put back), Steam closed. Whether
    it was done (True when there was nothing to clear); None when Steam runs (nothing is written then)."""
    configs = localconfigs(steam) if steam else []
    marker = os.path.normcase(os.path.join(os.path.abspath(out), ""))
    clear = [p for p in configs if os.path.normcase(current_launch_option(read_text(p)) or "").find(marker) >= 0]
    if not clear:
        return True
    if steam_running():
        print("  Steam is running: quit Steam (Steam > Exit), then run this again; it writes its settings back when it quits")
        return None
    for path in clear:
        text = read_text(path)
        before = (saved or {}).get(path)
        shutil.copy2(path, path + ".lokr-backup")
        with open(path + ".lokr-tmp", "w", encoding="utf-8", newline="") as f:
            f.write(edit_launch_option(text, before))
        os.replace(path + ".lokr-tmp", path)
        print("  %s: launch option %s (Play starts the Steam game again)" % (path, "put back to the game's own, " + before if before else "removed"))
    return True


def has_entries(folder):
    """Whether a folder exists and holds anything."""
    return os.path.isdir(folder) and any(True for _ in os.scandir(folder))


def remove(path):
    """Removes a file or a folder (not following links)."""
    if os.path.isdir(path) and not os.path.islink(path):
        shutil.rmtree(path)
    elif os.path.lexists(path):
        os.remove(path)


def uninstall(args):
    """The uninstall command: Steam's Play put back (only an option starting this workspace), the shortcuts the build made
    removed, then the workspace's own files (WORKSPACE_FILES: nothing else in the folder is touched), game/Mods kept
    unless --delete-mods or it is empty; the folder itself removed when nothing is left."""
    out = os.path.abspath(args.out or default_out())
    copy = os.path.join(out, "game")
    state_path = os.path.join(out, "game-build-state.json")
    if not os.path.isfile(state_path) and not os.path.isfile(os.path.join(copy, "legends.exe")):
        print("no moddable copy in %s: nothing to uninstall" % out)
        return 0
    state = json.loads(read_text(state_path)) if os.path.isfile(state_path) else {}
    mods = os.path.join(copy, "Mods")
    for left in ("Mods.kept", "Mods.aside"):
        if has_entries(os.path.join(out, left)) and not os.path.exists(mods):
            os.replace(os.path.join(out, left), mods)
    keep = has_entries(mods) and not args.delete_mods
    if not args.yes:
        answer = input("Uninstall the moddable copy in %s (Steam's Play put back, its shortcuts and files removed%s)? [y/N] "
                       % (out, ", your mods in %s kept" % mods if keep else "")).strip().lower()
        if answer not in ("y", "yes"):
            print("not uninstalled")
            return 1
    game = None if args.steam else SteamGame.find(os.path.abspath(args.game) if args.game else None)
    steam = os.path.abspath(args.steam) if args.steam else game.steam if game else None
    cleared = clear_launch_option(steam, out, state.get("launchOptionsBefore"))
    if not cleared:
        return STEAM_RUNNING if cleared is None else 1
    for path in localconfigs(steam) if steam else []:
        if os.path.isfile(path + ".lokr-backup"):
            os.remove(path + ".lokr-backup")
    for path in remove_shortcuts(out, state.get("shortcuts", [])):
        print("  removed the shortcut " + path)
    for name in WORKSPACE_FILES:
        path = os.path.join(out, name)
        if name == "game" and keep and os.path.isdir(path):
            for entry in os.listdir(path):
                if entry != "Mods":
                    remove(os.path.join(path, entry))
            continue
        remove(path)
    if keep:
        print("UNINSTALLED: the moddable copy is removed; your mods stay in " + mods)
    else:
        if os.path.isdir(out) and not os.listdir(out):
            os.rmdir(out)
        print("UNINSTALLED: the moddable copy is removed")
    return 0


def studio_pending(state, stamp):
    """Whether a workspace's Mod Studio must be put in again (with its launchers): its copy is named (identity done) and
    the studio step wasn't done yet (a workspace from before it) or was done from another Mod Studio (stamp: studio_stamp;
    None for the copy without it)."""
    return "identity" in state["done"] and ("studio" not in state["done"] or state.get("studioFrom") != stamp)


def main():
    sys.stdout.reconfigure(line_buffering=True)
    if len(sys.argv) > 1 and sys.argv[1] == "uninstall":
        parser = argparse.ArgumentParser(prog="lokr-game.py uninstall")
        parser.add_argument("--out")
        parser.add_argument("--game")
        parser.add_argument("--steam")
        parser.add_argument("--delete-mods", action="store_true")
        parser.add_argument("--yes", action="store_true")
        sys.exit(uninstall(parser.parse_args(sys.argv[2:])))
    if len(sys.argv) > 1 and sys.argv[1] == "steam-launch":
        parser = argparse.ArgumentParser(prog="lokr-game.py steam-launch")
        parser.add_argument("action", choices=["on", "off", "status"])
        parser.add_argument("--out")
        parser.add_argument("--game")
        parser.add_argument("--steam")
        parser.add_argument("--dev", action="store_true")
        parser.add_argument("--replace", action="store_true")
        sys.exit(steam_launch(parser.parse_args(sys.argv[2:])))
    parser = argparse.ArgumentParser()
    parser.add_argument("--game")
    parser.add_argument("--out")
    parser.add_argument("--sources")
    parser.add_argument("--patches", action="append")
    parser.add_argument("--assetripper")
    parser.add_argument("--roslyn-from")
    parser.add_argument("--from", dest="start", choices=STEPS)
    parser.add_argument("--until", choices=STEPS)
    parser.add_argument("--steam-launch-option", action="store_true")
    parser.add_argument("--keep-rip", action="store_true")
    parser.add_argument("--profile-ok", action="store_true")
    parser.add_argument("--dev", action="store_true")
    parser.add_argument("--studio")
    parser.add_argument("--no-studio", action="store_true")
    parser.add_argument("--no-shortcuts", action="store_true")
    parser.add_argument("--tools")
    parser.add_argument("--steam")
    args = parser.parse_args()
    build = GameBuild(args)
    steps = [s for s in STEPS if build.uses_recipe() or s not in SOURCE_STEPS or s == "place"]
    stamp = build.stamp()
    if not args.start and "place" in build.state["done"] and (stamp is None or build.state.get("repository") != stamp):
        print("This repository changed since the workspace was built: its files are placed again and the steps after run again.")
        build.state["done"] = [s for s in build.state["done"] if STEPS.index(s) < STEPS.index("place")]
    if not args.start and studio_pending(build.state, studio_stamp(build.studio)):
        if "studio" in build.state["done"]:
            print("Mod Studio changed since the workspace was built: it is put in again and its launchers written again.")
        build.state["done"] = [s for s in build.state["done"] if s not in ("studio", "launch")]
    todo = steps[steps.index(args.start):] if args.start else [s for s in steps if s not in build.state["done"]]
    if args.until:
        todo = todo[:todo.index(args.until) + 1] if args.until in todo else []
    if build.uses_recipe() and "rip" not in todo and any(s in todo for s in ("apply-rip", "convert", "apply", "kv", "apply-kv")) and not os.path.isdir(os.path.join(build.work, "rip")):
        todo = ["rip"] + todo
    total = time.time()
    print("STEPS " + " ".join(todo))
    for step in todo:
        started = time.time()
        print("== %s" % step)
        ok = getattr(build, "step_" + step.replace("-", "_"))()
        print("   %s in %d s" % ("done" if ok else "FAILED", time.time() - started))
        if not ok:
            print("BUILD STOPPED at %s: fix what it says, then run again (it goes on from there)" % step)
            sys.exit(1)
        build.note(step)
    print("BUILD DONE in %d s: the moddable copy is %s" % (time.time() - total, build.copy))


if __name__ == "__main__":
    main()
