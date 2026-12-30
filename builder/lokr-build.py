#!/usr/bin/env python3
"""Builds the moddable Legends of Kingdom Rush's Unity project and its player from your own copy of the game.
Run it from the lokr-mod-studio repository (this file is its builder/lokr-build.py).

It makes a workspace folder holding the moddable game's Unity project (reconstructed-project/), in steps; each step done
is noted in the workspace's build-state.json, so a run that stopped goes on from the step that failed (--from STEP runs
again from that one):
  check      the game's folder, Unity 2020.3.18f1, AssetRipper 2.0.0.0, Python, the disk space
  rip        AssetRipper rips your copy of the game, its scripts decompiled (work/rip)
  place      this repository's own files put in place: the project's files of ours
  apply-rip  the recipe rebuilds the files made from the rip alone, each checked by its SHA-256 (the game's helper
             classes the converters read among them)
  convert    the game's Lua content converted (reading those helpers), its sounds' headers fixed (work/converted)
  apply      the files made from the converted content too (all but those made from the KeyValues conversion,
             which needs Unity: apply-kv)
  roslyn     the compiler mods' C# is compiled with, fetched from NuGet and checked by hash (roslyn.json)
  unity-kv   Unity converts the game's KeyValues content (abilities, units, text tables) as the project did
  apply-kv   the rest of the recipe
  bundles    the game's asset bundles copied from the rip into the project (StreamingAssets/AssetBundles/Windows);
             on Linux, the Linux bundles the Editor loads built from the project (tools/build-linux.sh bundles)
  generate   Unity makes what the project makes from the game itself: the animation timelines, the sound group
             index and the test fixtures made from the game's art (the baked rig; the mod bundles, for this system) (generated.json
             lists them, each but the bundles and the baked rig's rig.json checked by hash)
  verify     every file checked against what this repository says it is
  player     the moddable game's player for this system, built and smoke-tested (tools/build-player.py): on Windows
             reconstructed-project/builds/windows/legends.exe, on Linux builds/linux/legends.x86_64

Usage: builder/lokr-build.py --game DIR --out DIR [--unity PATH] [--assetripper PATH] [--roslyn-from DIR] [--from STEP] [--until STEP]
  --game         the game's folder (holding legends.exe; on Linux under Steam's steamapps/common/)
  --out          the workspace to build into (an empty folder the first time)
  --unity        Unity 2020.3.18f1's executable (default: Unity Hub's place for it on this system)
  --assetripper  AssetRipper.GUI.Free 2.0.0 (default: <out>/tools/AssetRipper.GUI.Free[.exe], fetched there from
                 AssetRipper's GitHub release and checked by hash when missing)
  --roslyn-from  a folder already holding the Roslyn DLLs (checked by hash), instead of fetching them from NuGet
Nothing of the game leaves your machine, and nothing here is the game's: the recipe holds only our changes to it.
"""
import argparse
import gzip
import hashlib
import json
import os
import platform
import shutil
import ssl
import subprocess
import sys
import time
import urllib.error
import urllib.request
import zipfile

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.dirname(HERE)
STEPS = ["check", "rip", "place", "apply-rip", "convert", "apply", "roslyn", "unity-kv", "apply-kv", "bundles", "generate", "verify", "player"]
UNITY_VERSION = "2020.3.18f1"
KV_SOURCES = ("converted/kv/", "converted/localization/")
DISK_GB = 40
GAME_BUILDS = {"bdc1bf5b9da43ab2a19ebe05e87b160312dd367366601ee4dd8e9c432c0b55db": "Steam build 20286593"}
ASSETRIPPER = {"version": "2.0.0", "url": "https://github.com/AssetRipper/AssetRipper/releases/download/2.0.0/",
               "Windows": ("AssetRipper_win_x64.zip", "9a7ef0e7c5c3ea5b90b4e6d855e2d98d5f7ec8c3f9e26fccbc194c6a7b01baf7"),
               "Linux": ("AssetRipper_linux_x64.tar.xz", "6f5d4352d36795b944243eb3ec790ec37dbca6d6756e52605bc8616e042d384e")}


def load(name):
    """One of the builder's scripts as a module."""
    import importlib.util
    spec = importlib.util.spec_from_file_location(name.replace("-", "_"), os.path.join(HERE, name + ".py"))
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    return module


def download(url, path):
    """Downloads url to path, through Windows' own curl.exe when Python can't verify the site's certificate there (a
    fresh Windows fetches a root certificate only when its own network code first needs it; Python only reads them)."""
    part = path + ".part"
    try:
        urllib.request.urlretrieve(url, part)
    except (urllib.error.URLError, ssl.SSLError) as error:
        unverified = isinstance(error, ssl.SSLCertVerificationError) or isinstance(getattr(error, "reason", None), ssl.SSLCertVerificationError)
        if platform.system() != "Windows" or not unverified:
            raise
        subprocess.run(["curl.exe", "--fail", "--location", "--silent", "--show-error", "--output", part, url], check=True)
    os.replace(part, path)


def default_unity():
    """Unity Hub's place for Unity 2020.3.18f1 on this system."""
    if platform.system() == "Windows":
        return os.path.join(os.environ.get("ProgramFiles", r"C:\Program Files"), "Unity", "Hub", "Editor", UNITY_VERSION, "Editor", "Unity.exe")
    if platform.system() == "Darwin":
        return "/Applications/Unity/Hub/Editor/%s/Unity.app/Contents/MacOS/Unity" % UNITY_VERSION
    return os.path.expanduser("~/Unity/Hub/Editor/%s/Editor/Unity" % UNITY_VERSION)


def repository_stamp():
    """A hash of what this repository puts into a workspace (the recipe, the pinned lists, the project's files): a change
    means the workspace's placed files and everything made from them are stale."""
    digest = hashlib.sha256()
    for name in ("recipe/reconstruction.recipe.gz", "builder/generated.json", "builder/roslyn.json"):
        path = os.path.join(REPO, name)
        if os.path.isfile(path):
            digest.update(name.encode() + open(path, "rb").read())
    for folder, dirs, names in os.walk(os.path.join(REPO, "project")):
        dirs.sort()
        for name in sorted(names):
            path = os.path.join(folder, name)
            digest.update(os.path.relpath(path, REPO).replace(os.sep, "/").encode() + open(path, "rb").read())
    return digest.hexdigest()


class Build:
    """A build into a workspace: its folders, its state, and its steps."""

    def __init__(self, args):
        self.game = os.path.abspath(args.game)
        self.out = os.path.abspath(args.out)
        self.unity = args.unity or default_unity()
        self.roslyn_from = args.roslyn_from and os.path.abspath(args.roslyn_from)
        self.explicit_ripper = bool(args.assetripper)
        self.ripper = args.assetripper or os.path.join(self.out, "tools", "AssetRipper.GUI.Free" + (".exe" if platform.system() == "Windows" else ""))
        self.work = os.path.join(self.out, "work")
        self.project = os.path.join(self.out, "reconstructed-project")
        self.state_path = os.path.join(self.out, "build-state.json")
        self.state = json.load(open(self.state_path)) if os.path.exists(self.state_path) else {"done": []}

    def note(self, step):
        self.state["done"] = [s for s in self.state["done"] if s != step] + [step]
        self.state[step] = time.strftime("%Y-%m-%d %H:%M:%S")
        if step == "place":
            self.state["repository"] = repository_stamp()
        with open(self.state_path, "w") as f:
            json.dump(self.state, f, indent=1)

    def unity_run(self, log, *args, env=None):
        """Runs Unity in batch mode on the moddable game's project; its exit code (its log under work/logs/)."""
        os.makedirs(os.path.join(self.work, "logs"), exist_ok=True)
        command = [self.unity, "-batchmode", "-projectPath", os.path.join(self.project, "ExportedProject"), "-logFile", os.path.join(self.work, "logs", log)] + list(args)
        return self.with_metas_held(lambda: subprocess.call(command, env=dict(os.environ, **(env or {})), stdout=subprocess.DEVNULL, stderr=subprocess.STDOUT))

    def with_metas_held(self, run):
        """Runs Unity (run()) with every .meta whose asset isn't made yet set aside, since Unity deletes those when it
        opens the project and later makes new ones with new GUIDs; puts back each one whose asset is there after."""
        assets = os.path.join(self.project, "ExportedProject", "Assets")
        held = os.path.join(self.work, "held-metas")
        for folder, _, names in os.walk(assets):
            for name in names:
                path = os.path.join(folder, name)
                if name.endswith(".meta") and not os.path.exists(path[:-5]):
                    target = os.path.join(held, os.path.relpath(path, assets))
                    os.makedirs(os.path.dirname(target), exist_ok=True)
                    os.replace(path, target)
        try:
            return run()
        finally:
            for folder, _, names in os.walk(held):
                for name in names:
                    path = os.path.join(folder, name)
                    target = os.path.join(assets, os.path.relpath(path, held))
                    if os.path.exists(target[:-5]):
                        os.replace(path, target)

    def records(self, stage):
        """The recipe's records of a stage: "rip" (made from the rip alone), "converted" (from the converted content
        too, not the KeyValues conversion) or "kv" (from the KeyValues conversion)."""
        with gzip.open(os.path.join(REPO, "recipe", "reconstruction.recipe.gz"), "rt") as f:
            for line in f:
                record = json.loads(line)
                sources = [piece[0 if len(piece) == 7 else 1] for piece in record.get("pieces", []) if len(piece) > 1] + [record.get("rip", "")]
                kind = "kv" if any(s.startswith(KV_SOURCES) for s in sources) else "converted" if any(s.startswith("converted/") for s in sources) else "rip"
                if kind == stage:
                    yield record

    def apply(self, stage):
        recipe = load("recipe")
        rip = recipe.Rip(os.path.join(self.work, "rip"), os.path.join(self.work, "converted"))
        failed = 0
        done = 0
        for record in self.records(stage):
            try:
                data = recipe.rebuild(record, rip)
            except ValueError as error:
                print("  FAILED %s: %s" % (record["path"], error))
                failed += 1
                continue
            if recipe.sha(data) != record["sha"]:
                print("  FAILED %s: rebuilt, but not as it should be" % record["path"])
                failed += 1
                continue
            target = os.path.join(self.project, record["path"])
            os.makedirs(os.path.dirname(target), exist_ok=True)
            with open(target, "wb") as w:
                w.write(data)
            done += 1
        print("  %d files rebuilt from the game and checked, %d failed" % (done, failed))
        return failed == 0

    def fetch_assetripper(self):
        """Downloads the pinned AssetRipper release for this system into the workspace's tools/ and unpacks it, checked
        by the archive's SHA-256; a problem, or None."""
        pin = ASSETRIPPER.get(platform.system())
        if pin is None:
            return "no AssetRipper build is pinned for %s: give --assetripper" % platform.system()
        name, digest = pin
        folder = os.path.dirname(self.ripper)
        os.makedirs(folder, exist_ok=True)
        archive = os.path.join(self.work, name)
        os.makedirs(self.work, exist_ok=True)
        if not os.path.exists(archive):
            print("  fetching AssetRipper %s (%s)" % (ASSETRIPPER["version"], name))
            download(ASSETRIPPER["url"] + name, archive)
        if hashlib.sha256(open(archive, "rb").read()).hexdigest() != digest:
            os.remove(archive)
            return "the downloaded %s isn't the pinned AssetRipper %s (removed; try again)" % (name, ASSETRIPPER["version"])
        if name.endswith(".zip"):
            with zipfile.ZipFile(archive) as z:
                z.extractall(folder)
        else:
            import tarfile
            with tarfile.open(archive) as t:
                t.extractall(folder)
        if os.path.isfile(self.ripper):
            os.chmod(self.ripper, 0o755)
        return None

    def step_check(self):
        problems = []
        if not os.path.isfile(os.path.join(self.game, "legends.exe")):
            problems.append("no legends.exe in %s: give the game's folder (--game)" % self.game)
        dll = os.path.join(self.game, "legends_Data", "Managed", "Ironhide.Legends.dll")
        if os.path.isfile(dll):
            digest = hashlib.sha256(open(dll, "rb").read()).hexdigest()
            if digest in GAME_BUILDS:
                print("  the game: " + GAME_BUILDS[digest])
            else:
                problems.append("the game is a build this repository isn't made for (its Ironhide.Legends.dll is %s; made for %s): a version of this repository for your game's build is needed" % (digest[:16], ", ".join(GAME_BUILDS.values())))
        if not os.path.isfile(self.unity):
            problems.append("no Unity %s at %s: install it with Unity Hub (with your platform's build support), or give --unity" % (UNITY_VERSION, self.unity))
        if not os.path.isfile(self.ripper) and not self.explicit_ripper:
            problem = self.fetch_assetripper()
            if problem:
                problems.append(problem)
        if not os.path.isfile(self.ripper):
            problems.append("no AssetRipper at %s: download AssetRipper.GUI.Free %s for your system from AssetRipper's GitHub releases there, or give --assetripper" % (self.ripper, ASSETRIPPER["version"]))
        if os.path.isfile(self.unity) and platform.system() == "Linux" and not os.path.isdir(os.path.join(os.path.dirname(self.unity), "Data", "PlaybackEngines", "WindowsStandaloneSupport")):
            print("  note: this Unity has no Windows build support: mods' asset bundles won't be built for Windows, which players' Steam game is (add \"Windows Build Support (Mono)\" in Unity Hub)")
        if sys.version_info < (3, 8):
            problems.append("Python 3.8 or later is needed")
        os.makedirs(self.out, exist_ok=True)
        free = shutil.disk_usage(self.out).free / 1e9
        if free < DISK_GB:
            problems.append("%.0f GB free where the workspace goes; it needs about %d" % (free, DISK_GB))
        for problem in problems:
            print("  " + problem)
        return not problems

    def step_rip(self):
        target = os.path.join(self.work, "rip")
        if os.path.exists(target):
            shutil.rmtree(target)
        try:
            load("rip").rip(self.game, target, self.ripper, "Decompiled")
        except RuntimeError as error:
            print("  " + str(error))
            return False
        return True

    def step_convert(self):
        target = os.path.join(self.work, "converted")
        if os.path.exists(target):
            shutil.rmtree(target)
        scripts = os.path.join(self.project, "ExportedProject", "Assets", "Scripts")
        return subprocess.call([sys.executable, os.path.join(HERE, "convert-rip.py"), "--rip", os.path.join(self.work, "rip"), "--out", target, "--scripts", scripts]) == 0

    def step_place(self):
        source = os.path.join(REPO, "project")
        for folder, _, names in os.walk(source):
            for name in names:
                path = os.path.join(folder, name)
                destination = os.path.join(self.project, os.path.relpath(path, source))
                os.makedirs(os.path.dirname(destination), exist_ok=True)
                shutil.copy2(path, destination)
        return True

    def step_apply_rip(self):
        return self.apply("rip")

    def step_apply(self):
        return self.apply("converted")

    def step_roslyn(self):
        pins = json.load(open(os.path.join(HERE, "roslyn.json")))
        target = os.path.join(self.project, "ExportedProject", "Assets", "Plugins", "Roslyn")
        os.makedirs(target, exist_ok=True)
        cache = os.path.join(self.work, "nuget")
        os.makedirs(cache, exist_ok=True)
        ok = True
        for pin in pins["files"]:
            if self.roslyn_from:
                with open(os.path.join(self.roslyn_from, pin["file"]), "rb") as f:
                    data = f.read()
                if hashlib.sha256(data).hexdigest() != pin["sha256"]:
                    print("  %s in %s isn't the one the project uses" % (pin["file"], self.roslyn_from))
                    ok = False
                    continue
                with open(os.path.join(target, pin["file"]), "wb") as f:
                    f.write(data)
                continue
            package = os.path.join(cache, "%s.%s.nupkg" % (pin["package"], pin["version"]))
            if not os.path.exists(package):
                url = "https://www.nuget.org/api/v2/package/%s/%s" % (pin["package"], pin["version"])
                print("  fetching %s %s" % (pin["package"], pin["version"]))
                download(url, package)
            with zipfile.ZipFile(package) as z:
                data = z.read(pin["path"])
            if hashlib.sha256(data).hexdigest() != pin["sha256"]:
                print("  %s from %s %s isn't the one the project uses" % (pin["file"], pin["package"], pin["version"]))
                ok = False
                continue
            with open(os.path.join(target, pin["file"]), "wb") as f:
                f.write(data)
        return ok

    def step_unity_kv(self):
        resources = os.path.join(self.work, "rip", "ExportedProject", "Assets", "Resources")
        converted = os.path.join(self.work, "converted")
        for folder, extra in (("kv", ["-keep-first"]), ("localization", ["-localization"])):
            target = os.path.join(converted, folder)
            if os.path.exists(target):
                shutil.rmtree(target)
            code = self.unity_run("kv-%s.log" % folder, "-executeMethod", "KeyValuesJsonCli.Run", "-mod", resources, "-out", target, *extra)
            if code != 0:
                print("  Unity's KeyValues conversion (%s) failed (exit %d, work/logs/kv-%s.log)" % (folder, code, folder))
                return False
        return True

    def step_apply_kv(self):
        return self.apply("kv")

    def step_bundles(self):
        source = os.path.join(self.work, "rip", "ExportedProject", "Assets", "StreamingAssets", "AssetBundles", "Windows")
        target = os.path.join(self.project, "ExportedProject", "Assets", "StreamingAssets", "AssetBundles", "Windows")
        if not os.path.isdir(source):
            print("  the rip has no asset bundles (%s)" % source)
            return False
        if os.path.exists(target):
            shutil.rmtree(target)
        shutil.copytree(source, target)
        if platform.system() == "Linux":
            code = self.with_metas_held(lambda: subprocess.call(["bash", os.path.join(self.project, "tools", "build-linux.sh"), "bundles"], env=dict(os.environ, UNITY=self.unity)))
            if code != 0:
                print("  the Linux bundles failed (exit %d)" % code)
                return False
        if platform.system() == "Windows":
            code = self.unity_run("windows-editor-bundles.log", "-executeMethod", "LinuxBundleBuild.BuildWindowsEditor")
            if code != 0:
                print("  the Windows Editor's bundles failed (exit %d, work/logs/windows-editor-bundles.log)" % code)
                return False
        return True

    def step_generate(self):
        made = json.load(open(os.path.join(HERE, "generated.json")))
        if self.unity_run("timelines.log", "-executeMethod", "AnimationTimelineExporter.ExportForBuilder", "-kinds", ",".join(made["timelineKinds"])) != 0:
            print("  the animation timelines failed (work/logs/timelines.log)")
            return False
        results = os.path.join(self.work, "logs", "soundgroups.xml")
        self.unity_run("soundgroups.log", "-runTests", "-testPlatform", "EditMode", "-testFilter", "SoundGroupIndexTests", "-testResults", results, env={"LOKR_RECORD_GOLDENS": "1"})
        if self.unity_run("fixture-rig.log", "-executeMethod", "FixtureRigBake.Run") != 0:
            print("  the baked-rig fixture failed (work/logs/fixture-rig.log)")
            return False
        if self.unity_run("fixture-bundles.log", "-executeMethod", "ModBundleFixtureBuild.RunWindows" if platform.system() == "Windows" else "ModBundleFixtureBuild.Run") != 0:
            print("  the bundle fixtures failed (work/logs/fixture-bundles.log)")
            return False
        return self.check_files(made["files"])

    def check_files(self, expected):
        """Whether every file listed is there with its SHA-256; says which aren't."""
        wrong = [path for path, digest in sorted(expected.items())
                 if not os.path.isfile(os.path.join(self.project, path)) or hashlib.sha256(open(os.path.join(self.project, path), "rb").read()).hexdigest() != digest]
        for path in wrong[:20]:
            print("  not as it should be: " + path)
        print("  %d of %d files as they should be" % (len(expected) - len(wrong), len(expected)))
        return not wrong

    def step_verify(self):
        expected = {}
        with gzip.open(os.path.join(REPO, "recipe", "reconstruction.recipe.gz"), "rt") as f:
            for line in f:
                record = json.loads(line)
                expected[record["path"]] = record["sha"]
        expected.update(json.load(open(os.path.join(HERE, "generated.json")))["files"])
        project = os.path.join(REPO, "project")
        for folder, _, names in os.walk(project):
            for name in names:
                path = os.path.join(folder, name)
                expected[os.path.relpath(path, project).replace(os.sep, "/")] = hashlib.sha256(open(path, "rb").read()).hexdigest()
        for pin in json.load(open(os.path.join(HERE, "roslyn.json")))["files"]:
            expected["ExportedProject/Assets/Plugins/Roslyn/" + pin["file"]] = pin["sha256"]
        return self.check_files(expected)

    def step_player(self):
        script = os.path.join(self.project, "tools", "build-player.py")
        for step in ("player", "smoke"):
            code = self.with_metas_held(lambda: subprocess.call([sys.executable, script, step, "--unity", self.unity], env=dict(os.environ, UNITY=self.unity)))
            if code != 0:
                print("  the player's %s failed (exit %d; logs in reconstructed-project/test-output/)" % (step, code))
                return False
        return True


def main():
    sys.stdout.reconfigure(line_buffering=True)
    parser = argparse.ArgumentParser()
    parser.add_argument("--game", required=True)
    parser.add_argument("--out", required=True)
    parser.add_argument("--unity")
    parser.add_argument("--assetripper")
    parser.add_argument("--roslyn-from")
    parser.add_argument("--from", dest="start", choices=STEPS)
    parser.add_argument("--until", choices=STEPS)
    args = parser.parse_args()
    build = Build(args)
    if not args.start and "place" in build.state["done"] and build.state.get("repository") != repository_stamp():
        print("This repository changed since the workspace was built: its files are placed again and the steps after run again.")
        build.state["done"] = STEPS[:STEPS.index("place")]
    steps = STEPS[STEPS.index(args.start):] if args.start else [s for s in STEPS if s not in build.state["done"]]
    if args.until:
        steps = steps[:steps.index(args.until) + 1] if args.until in steps else []
    for step in steps:
        started = time.time()
        print("== %s" % step)
        ok = getattr(build, "step_" + step.replace("-", "_"))()
        print("   %s in %d s" % ("done" if ok else "FAILED", time.time() - started))
        if not ok:
            print("BUILD STOPPED at %s: fix what it says, then run again (it goes on from there)" % step)
            sys.exit(1)
        build.note(step)
    print("BUILD DONE: %s" % build.out)


if __name__ == "__main__":
    main()
