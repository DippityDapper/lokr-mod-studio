#!/usr/bin/env python3
"""Converts a rip's Lua content as workstream K converted the game's: the
builder's step after the rip, whose output recipes take pieces from like the rip's own files.

The converters are K's (tools/archive/luaconv/), run as K5 ran them: one output folder per Lua folder, quests and
encounters into JSON plus C# hook classes (namespace Ironhide.Legends.Content.Quests|Encounters.<Folder>), the balance
config and the data files (items, loot tables, map modifiers) into JSON plus C#. A file a converter refuses is listed
with its reason: K hand-ported those, so their recipe pieces are text of ours. The sounds' WAV files are copied with
the header sizes the extraction left at 0 filled in (fix_wavs). The KeyValues files (abilities, units, text tables)
are converted in Unity, by the reconstruction's KeyValuesJsonCli -mod <the rip's Resources>, into kv/ and
localization/ beside these.

Usage: tools/convert-rip.py --rip DIR --out DIR [--scripts DIR]
  --rip  a rip's folder (holding ExportedProject/, tools/rip.py)
  --out  an empty or missing folder: quests/, encounters/, config/, data/ (JSON) and cs/ (C#) go there
  --scripts  the Assets/Scripts the converters read the game's helper classes from (their signatures type the hooks:
         CinematicHelper, CinematicMapHelper, AbilitiesHelper, ...); default this project's. The builder gives its
         project's, rebuilt from the rip first.
Prints what each converter made and refused, and exits 1 when a converter fails outright.
"""
import argparse
import os
import struct
import subprocess
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
CONVERTERS = os.path.join(os.path.dirname(os.path.abspath(__file__)), "archive", "luaconv")
BALANCE = os.path.join("ExportedProject", "Assets", "Resources", "balance")
DATA = [("items/basicItems.txt", "items"), ("loottables/LootTables.txt", "loottables"), ("loottables/AdventureMetagameLootTables.txt", "loottables"),
        ("loottables/LootTableExample.txt", "loottables"), ("mapmodifiers/basicMapModifiers.txt", "mapmodifiers"),
        ("questscustomfunctions/eventPriorities.txt", "custom"), ("questscustomfunctions/obelisks.txt", "custom")]
ROOT_QUESTS = [("questsdefinitions/roguelike/RLDefault.txt", "Global"), ("questsdefinitions/quest_dev_needed.txt", "Dev")]


def folder_name(name):
    """A Lua folder's name as K's namespaces and folders have it: forest, Forest; testcombats, Testcombats."""
    return name[:1].upper() + name[1:]


def run(command, log, scripts=None):
    """Runs a converter (reading the game's helper classes under scripts, else this project's); its exit code, its
    output appended to the log."""
    result = subprocess.run([sys.executable] + command, capture_output=True, text=True, env=dict(os.environ, **({"LUACONV_SCRIPTS": scripts} if scripts else {})))
    log.write("$ " + " ".join(command[:3]) + " ...\n" + result.stdout + result.stderr + "\n")
    return result.returncode, result.stdout + result.stderr


def jobs(balance, out):
    """The converter runs for a rip's balance folder: (label, command)."""
    found = []
    for kind, lua_root, converter in (("quests", "questsdefinitions/roguelike", "convert_quests.py"), ("encounters", "encounterdefinitions/roguelike", "convert_encounters.py"),
                                      ("encounters", "encounterdefinitions", "convert_encounters.py")):
        root = os.path.join(balance, lua_root)
        if not os.path.isdir(root):
            continue
        for name in sorted(os.listdir(root)):
            folder = os.path.join(root, name)
            if not os.path.isdir(folder) or (lua_root == "encounterdefinitions" and name == "roguelike"):
                continue
            namespace = "Ironhide.Legends.Content.%s.%s" % ("Quests" if kind == "quests" else "Encounters", folder_name(name))
            found.append(("%s %s" % (kind, name), [os.path.join(CONVERTERS, converter), folder, "--json", os.path.join(out, kind, name),
                                                    "--cs", os.path.join(out, "cs", folder_name(kind), folder_name(name)), "--namespace", namespace]))
    for path, folder in ROOT_QUESTS:
        lua = os.path.join(balance, path)
        if os.path.isfile(lua):
            found.append(("quests " + path, [os.path.join(CONVERTERS, "convert_quests.py"), lua, "--json", os.path.join(out, "quests", "root-" + folder.lower()),
                                             "--cs", os.path.join(out, "cs", "Quests", "Root" + folder), "--namespace", "Ironhide.Legends.Content.Quests." + folder]))
    config = os.path.join(balance, "configs", "Config.txt")
    if os.path.isfile(config):
        found.append(("config", [os.path.join(CONVERTERS, "convert_config.py"), config, "--json", os.path.join(out, "config", "BalanceConfig.json"),
                                 "--cs", os.path.join(out, "cs", "Balance", "BalanceConfig.cs"), "--namespace", "Ironhide.Legends.Content.Balance"]))
    for path, kind in DATA:
        lua = os.path.join(balance, path)
        if os.path.isfile(lua):
            name = os.path.splitext(os.path.basename(path))[0]
            found.append(("data " + path, [os.path.join(CONVERTERS, "convert_data.py"), lua, "--kind", kind, "--json", os.path.join(out, "data", name + ".json"),
                                           "--cs", os.path.join(out, "cs", "Data"), "--namespace", "Ironhide.Legends.Content.Data"]))
    return found


def fix_wavs(rip, out):
    """Copies the rip's WAV files into out/wav/ (by their path in the rip) with the RIFF and data sizes the extraction
    left at 0 filled in, as tools/fix-wav-headers.py fixed the project's (2026-11-24: all 925 of the project's sounds
    are such copies); how many it fixed."""
    fixed = 0
    assets = os.path.join(rip, "ExportedProject")
    for folder, _, names in os.walk(assets):
        for name in names:
            if not name.lower().endswith(".wav"):
                continue
            with open(os.path.join(folder, name), "rb") as f:
                data = bytearray(f.read())
            if data[:4] == b"RIFF" and data[8:16] == b"WAVEfmt " and data[36:40] == b"data" and struct.unpack("<I", data[4:8])[0] == 0 and struct.unpack("<I", data[40:44])[0] == 0:
                struct.pack_into("<I", data, 4, len(data) - 8)
                struct.pack_into("<I", data, 40, len(data) - 44)
                fixed += 1
            target = os.path.join(out, "wav", os.path.relpath(os.path.join(folder, name), rip))
            os.makedirs(os.path.dirname(target), exist_ok=True)
            with open(target, "wb") as f:
                f.write(data)
    return fixed


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--rip", required=True)
    parser.add_argument("--out", required=True)
    parser.add_argument("--scripts")
    args = parser.parse_args()
    balance = os.path.join(os.path.abspath(args.rip), BALANCE)
    out = os.path.abspath(args.out)
    if os.path.exists(out) and os.listdir(out):
        print("CONVERT FAILED: %s isn't empty" % out)
        sys.exit(1)
    os.makedirs(out, exist_ok=True)
    failed = 0
    with open(os.path.join(out, "convert.log"), "w") as log:
        for label, command in jobs(balance, out):
            for flag in ("--json", "--cs"):
                target = command[command.index(flag) + 1]
                os.makedirs(target if not os.path.splitext(target)[1] else os.path.dirname(target), exist_ok=True)
            code, said = run(command, log, args.scripts and os.path.abspath(args.scripts))
            refused = sum(1 for line in said.splitlines() if "refused" in line.lower())
            print("%-32s %s%s" % (label, "ok" if code == 0 else "FAILED (exit %d)" % code, ", %d refused" % refused if refused else ""))
            failed += code != 0
    print("%-32s %d fixed" % ("sounds' WAV headers", fix_wavs(os.path.abspath(args.rip), out)))
    made = sum(len(files) for _, _, files in os.walk(out)) - 1
    print("CONVERT %s: %d files made, %d converter runs failed (log: convert.log)" % (out, made, failed))
    sys.exit(1 if failed else 0)


if __name__ == "__main__":
    main()
