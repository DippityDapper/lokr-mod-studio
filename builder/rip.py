#!/usr/bin/env python3
"""Rips a Legends of Kingdom Rush install with AssetRipper: the first step
of building the moddable game from a modder's own copy of the game.

AssetRipper 2.0.0.0 (its GUI build, run headless: a local web app) is started on a free port, the install's folder is
loaded and exported as a Unity project, and AssetRipper is stopped. Its default settings are the ones every export of
the reconstruction used (scripts Hybrid, streaming assets extracted, images PNG, sprites YAML, shaders dummy, ...;
the log of each run lists them), so none are changed.

Usage: tools/rip.py --install DIR --out DIR [--assetripper PATH] [--scripts MODE]
  --install      the game's folder (the one holding legends.exe)
  --out          an empty or missing folder to export into (ExportedProject/ and AuxiliaryFiles/ go there;
                 AssetRipper's log beside it, <out>.assetripper.log)
  --assetripper  AssetRipper.GUI.Free (default: ../tools/AssetRipper.GUI.Free beside this project)
  --scripts      how scripts are exported: Decompiled (every assembly as C#) or Hybrid (the default), ...
Exits 0 when the export finished, with its time and log path printed.
"""
import argparse
import os
import socket
import subprocess
import sys
import time
import urllib.parse
import urllib.request

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
DEFAULT_RIPPER = os.path.join(os.path.dirname(ROOT), "tools", "AssetRipper.GUI.Free")


DEFAULTS = {"BundledAssetsExportMode": "DirectExport", "ScriptContentLevel": "Level2", "AudioExportFormat": "Default", "ImageExportFormat": "Png",
            "LightmapTextureExportFormat": "Yaml", "SpriteExportMode": "Yaml", "ShaderExportMode": "Dummy", "TextExportMode": "Parse",
            "ScriptLanguageVersion": "AutoSafe", "ScriptExportMode": "Hybrid", "DefaultVersion": "0.0.0a0", "TargetVersion": "0.0.0a0",
            "PreferOriginalTextureExtension": "true", "EnableStaticMeshSeparation": "true"}


class NoRedirect(urllib.request.HTTPRedirectHandler):
    """AssetRipper answers each action with a redirect to its page; the answer itself is what matters."""

    def redirect_request(self, *args, **kwargs):
        return None


def free_port():
    """A port nothing listens on now."""
    with socket.socket() as s:
        s.bind(("127.0.0.1", 0))
        return s.getsockname()[1]


def post(port, action, fields, timeout):
    """Posts a form to an AssetRipper action; its HTTP status (a redirect means done)."""
    request = urllib.request.Request("http://127.0.0.1:%d/%s" % (port, action), data=urllib.parse.urlencode(fields).encode(), method="POST")
    opener = urllib.request.build_opener(NoRedirect)
    try:
        with opener.open(request, timeout=timeout) as response:
            return response.status
    except urllib.error.HTTPError as error:
        return error.code


def wait_up(port, process, seconds=60):
    """Waits until AssetRipper answers on its port (or stops); whether it answers."""
    for _ in range(seconds * 4):
        if process.poll() is not None:
            return False
        try:
            with urllib.request.urlopen("http://127.0.0.1:%d/" % port, timeout=2):
                return True
        except OSError:
            time.sleep(0.25)
    return False


def rip(install, out, ripper, scripts=None):
    """Exports the install into out with AssetRipper (its scripts exported in the mode given, else its default,
    Hybrid); the log's path. Raises RuntimeError when it fails."""
    if not os.path.isfile(os.path.join(install, "legends.exe")):
        raise RuntimeError("no legends.exe in %s: give the game's install folder" % install)
    if os.path.exists(out) and os.listdir(out):
        raise RuntimeError("%s isn't empty" % out)
    os.makedirs(out, exist_ok=True)
    log = out.rstrip("/") + ".assetripper.log"
    port = free_port()
    process = subprocess.Popen([ripper, "--headless", "--port", str(port), "--log-path", log], stdout=subprocess.DEVNULL, stderr=subprocess.STDOUT)
    try:
        if not wait_up(port, process):
            raise RuntimeError("AssetRipper didn't start (see %s)" % log)
        actions = [("LoadFolder", {"path": install}), ("Export/UnityProject", {"path": out})]
        if scripts:
            actions.insert(0, ("Settings/Update", dict(DEFAULTS, ScriptExportMode=scripts)))
        for action, fields in actions:
            status = post(port, action, fields, 3600)
            if status not in (200, 302):
                raise RuntimeError("AssetRipper's %s answered %d (see %s)" % (action, status, log))
        if not os.path.isdir(os.path.join(out, "ExportedProject")):
            raise RuntimeError("AssetRipper exported nothing (see %s)" % log)
    finally:
        process.terminate()
        try:
            process.wait(10)
        except subprocess.TimeoutExpired:
            process.kill()
    return log


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--install", required=True)
    parser.add_argument("--out", required=True)
    parser.add_argument("--assetripper", default=DEFAULT_RIPPER)
    parser.add_argument("--scripts", choices=["Decompiled", "Hybrid", "DllExportWithRenaming", "DllExportWithoutRenaming"])
    args = parser.parse_args()
    started = time.time()
    try:
        log = rip(os.path.abspath(args.install), os.path.abspath(args.out), args.assetripper, args.scripts)
    except RuntimeError as error:
        print("RIP FAILED: %s" % error)
        sys.exit(1)
    print("RIP OK: %s in %d s (log %s)" % (args.out, time.time() - started, log))


if __name__ == "__main__":
    main()
