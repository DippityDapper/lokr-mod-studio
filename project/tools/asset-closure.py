#!/usr/bin/env python3
"""The assets and scripts something shown needs (workstream W), found by following asset references.

port-closure.py finds the code a tool needs by compiling; a scene or a bundled prefab names its
scripts and art by guid instead, which no compile reaches. This walks those references: from the
roots (asset paths, or "bundle:NAME" for every asset Unity builds into that bundle), each
text-serialized asset's guids are followed to the assets they name, and a shader's #include files
(next to it; Unity's own includes are skipped), until nothing new is found.
Scripts (.cs) are where the walk stops; they are the entries for port-closure.py.

Usage: tools/asset-closure.py --name NAME ROOT [ROOT ...] [--skip-bundles]
  ROOT          an asset path below ExportedProject (Assets/krlegendsfightgameplay02.unity), or
                bundle:NAME (bundle:units)
  --skip-bundles  stop at assets that are in a bundle (their art ships in the bundle files; only
                  their scripts are walked into)
Writes test-output/assets/<name>/: scripts.tsv (script, assembly folder, named by), assets.tsv
(asset, bytes, bundle, named by), report.txt (scripts by assembly folder, assets by kind and top
folder, with sizes).
"""
import argparse
import collections
import os
import re

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
PROJECT = os.path.join(ROOT, "ExportedProject")
TEXT_KINDS = {".unity", ".prefab", ".asset", ".mat", ".controller", ".overrideController", ".anim", ".playable", ".mask", ".spriteatlas", ".physicsMaterial2D", ".physicMaterial", ".guiskin", ".fontsettings", ".lighting", ".renderTexture", ".cubemap", ".flare"}
GUID = re.compile(rb"guid: ([0-9a-f]{32})")
SHADER_KINDS = {".shader", ".cginc", ".hlsl", ".glslinc"}
INCLUDE = re.compile(r'^\s*#include\s+"([^"]+)"', re.M)
META_GUID = re.compile(r"^guid: ([0-9a-f]{32})$", re.M)
META_BUNDLE = re.compile(r"^  assetBundleName: (\S+)$", re.M)


def index():
    """Every asset's guid, path (relative to the project) and bundle (a folder's bundle applies to what's in it)."""
    by_guid = {}
    bundle_of = {}
    folder_bundle = {}
    for directory, folders, names in os.walk(os.path.join(PROJECT, "Assets")):
        folders.sort()
        for name in sorted(names):
            if not name.endswith(".meta"):
                continue
            meta = open(os.path.join(directory, name), encoding="utf-8", errors="replace").read()
            found = META_GUID.search(meta)
            path = os.path.relpath(os.path.join(directory, name[:-5]), PROJECT).replace(os.sep, "/")
            if found:
                by_guid[found.group(1)] = path
            bundle = META_BUNDLE.search(meta)
            if bundle:
                if os.path.isdir(os.path.join(PROJECT, path)):
                    folder_bundle[path + "/"] = bundle.group(1)
                else:
                    bundle_of[path] = bundle.group(1)
    for path in list(by_guid.values()):
        if path not in bundle_of:
            for folder, bundle in folder_bundle.items():
                if path.startswith(folder):
                    bundle_of[path] = bundle
                    break
    return by_guid, bundle_of


def assembly_folder(script):
    """The assembly folder a script compiles in (Assets/Scripts/<folder>/...), or its top folder."""
    parts = script.split("/")
    return "/".join(parts[:3]) if len(parts) > 3 and parts[1] == "Scripts" else "/".join(parts[:2])


DOC = re.compile(r"^--- !u!(\d+) &(-?\d+)( stripped)?$", re.M)
REF = r"%s: \{fileID: (-?\d+)(?:, guid: ([0-9a-f]{32}))?"


def walk(starts, by_guid, bundle_of, skip_bundles):
    """Follows guid references from these assets; returns {script: named by}, {asset: named by} and the guids that name nothing."""
    queue = list(starts)
    named_by = dict((path, "root") for path in starts)
    scripts = {}
    assets = {}
    missing = collections.Counter()
    while queue:
        path = queue.pop()
        full = os.path.join(PROJECT, path)
        if path.endswith(".cs"):
            scripts[path] = named_by[path]
            continue
        if not os.path.isfile(full):
            continue
        assets[path] = named_by[path]
        if os.path.splitext(path)[1] in SHADER_KINDS:
            for include in INCLUDE.findall(open(full, encoding="utf-8", errors="replace").read()):
                target = os.path.normpath(os.path.join(os.path.dirname(path), include)).replace(os.sep, "/")
                if os.path.isfile(os.path.join(PROJECT, target)) and target not in named_by:
                    named_by[target] = path
                    queue.append(target)
            continue
        if os.path.splitext(path)[1] not in TEXT_KINDS:
            continue
        with open(full, "rb") as f:
            text = f.read()
        if not text.startswith(b"%YAML"):
            continue
        for guid in set(GUID.findall(text)):
            target = by_guid.get(guid.decode())
            if target is None:
                missing[guid.decode()] += 1
                continue
            if target in named_by:
                continue
            if skip_bundles and target in bundle_of and not target.endswith(".cs"):
                continue
            named_by[target] = path
            queue.append(target)
    return scripts, assets, missing


def scene_roots(scene, by_guid, bundle_of, skip_bundles):
    """The scripts each root object of a scene needs: its own components and its children's, and everything the prefabs placed under it name; {root name: set of scripts}."""
    text = open(os.path.join(PROJECT, scene), encoding="utf-8", errors="replace").read()
    marks = list(DOC.finditer(text))
    docs = {}
    for i, mark in enumerate(marks):
        docs[mark.group(2)] = (mark.group(1), bool(mark.group(3)), text[mark.end():marks[i + 1].start() if i + 1 < len(marks) else len(text)])

    def ref(body, key):
        found = re.search(REF % key, body)
        return (found.group(1), found.group(2)) if found else (None, None)

    father = {}
    owner = {}
    names = {}
    instance_of = {}
    instance_parent = {}
    instance_source = {}
    for file_id, (kind, stripped, body) in docs.items():
        if kind == "1" and not stripped:
            found = re.search(r"^  m_Name: (.*)$", body, re.M)
            names[file_id] = found.group(1).strip() if found else file_id
        if stripped:
            instance_of[file_id] = ref(body, "m_PrefabInstance")[0]
        if kind in ("4", "224") and not stripped:
            father[file_id] = ref(body, "m_Father")[0]
            owner[file_id] = ref(body, "m_GameObject")[0]
        if kind == "1001":
            instance_parent[file_id] = ref(body, "m_TransformParent")[0]
            instance_source[file_id] = ref(body, "m_SourcePrefab")[1]
    transform_of = dict((go, t) for t, go in owner.items())

    def root_of_transform(transform, depth=0):
        if depth > 200:
            return transform
        if transform in instance_of:
            return root_of_instance(instance_of[transform], depth + 1)
        up = father.get(transform)
        if up in (None, "0"):
            return names.get(owner.get(transform), transform)
        return root_of_transform(up, depth + 1)

    def root_of_instance(instance, depth=0):
        parent = instance_parent.get(instance)
        if parent in (None, "0"):
            source = by_guid.get(instance_source.get(instance), "")
            return "prefab " + os.path.splitext(os.path.basename(source))[0]
        return root_of_transform(parent, depth + 1)

    roots = collections.defaultdict(set)
    for file_id, (kind, stripped, body) in docs.items():
        if kind == "114" and not stripped:
            script = by_guid.get(ref(body, "m_Script")[1] or "")
            go = ref(body, "m_GameObject")[0]
            if script and script.endswith(".cs"):
                where = root_of_instance(instance_of[go]) if go in instance_of else root_of_transform(transform_of.get(go, go))
                roots[where].add(script)
        if kind == "1001":
            source = by_guid.get(instance_source[file_id] or "")
            if source:
                found, _, _ = walk([source], by_guid, bundle_of, skip_bundles)
                roots[root_of_instance(file_id)].update(found)
    return roots


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--name", required=True)
    parser.add_argument("--skip-bundles", action="store_true")
    parser.add_argument("--scene-roots", action="store_true", help="for a scene root: also list the scripts each of its root objects needs (roots.txt)")
    parser.add_argument("roots", nargs="+")
    args = parser.parse_args()
    by_guid, bundle_of = index()
    if args.scene_roots:
        out = os.path.join(ROOT, "test-output", "assets", args.name)
        os.makedirs(out, exist_ok=True)
        roots = scene_roots(args.roots[0], by_guid, bundle_of, args.skip_bundles)
        with open(os.path.join(out, "roots.txt"), "w") as f:
            for name, found in sorted(roots.items(), key=lambda kv: -len(kv[1])):
                game = sorted(s for s in found if s.startswith("Assets/Scripts/Ironhide.Legends"))
                f.write("%s: %d scripts, %d game\n" % (name, len(found), len(game)))
                for script in game:
                    f.write("    " + script + "\n")
        print("roots: %d, see %s" % (len(roots), os.path.join(out, "roots.txt")))
    queue = []
    named_by = {}
    for root in args.roots:
        if root.startswith("bundle:"):
            for path, bundle in sorted(bundle_of.items()):
                if bundle == root[7:] and path not in named_by and not os.path.isdir(os.path.join(PROJECT, path)):
                    named_by[path] = root
                    queue.append(path)
        else:
            named_by[root] = "root"
            queue.append(root)
    scripts = {}
    assets = {}
    missing = collections.Counter()
    while queue:
        path = queue.pop()
        full = os.path.join(PROJECT, path)
        if path.endswith(".cs"):
            scripts[path] = named_by[path]
            continue
        if not os.path.isfile(full):
            continue
        assets[path] = named_by[path]
        if os.path.splitext(path)[1] in SHADER_KINDS:
            for include in INCLUDE.findall(open(full, encoding="utf-8", errors="replace").read()):
                target = os.path.normpath(os.path.join(os.path.dirname(path), include)).replace(os.sep, "/")
                if os.path.isfile(os.path.join(PROJECT, target)) and target not in named_by:
                    named_by[target] = path
                    queue.append(target)
            continue
        if os.path.splitext(path)[1] not in TEXT_KINDS:
            continue
        with open(full, "rb") as f:
            text = f.read()
        if not text.startswith(b"%YAML"):
            continue
        for guid in set(GUID.findall(text)):
            target = by_guid.get(guid.decode())
            if target is None:
                missing[guid.decode()] += 1
                continue
            if target in named_by:
                continue
            if args.skip_bundles and target in bundle_of and not target.endswith(".cs"):
                continue
            named_by[target] = path
            queue.append(target)
    out = os.path.join(ROOT, "test-output", "assets", args.name)
    os.makedirs(out, exist_ok=True)
    with open(os.path.join(out, "scripts.tsv"), "w") as f:
        f.write("script\tassembly folder\tnamed by\n")
        for script in sorted(scripts):
            f.write("%s\t%s\t%s\n" % (script, assembly_folder(script), scripts[script]))
    sizes = {path: os.path.getsize(os.path.join(PROJECT, path)) for path in assets}
    with open(os.path.join(out, "assets.tsv"), "w") as f:
        f.write("asset\tbytes\tbundle\tnamed by\n")
        for path in sorted(assets):
            f.write("%s\t%d\t%s\t%s\n" % (path, sizes[path], bundle_of.get(path, ""), assets[path]))
    lines = ["roots: " + " ".join(args.roots) + (" (bundled assets not walked)" if args.skip_bundles else ""), "", "scripts by assembly folder: %d" % len(scripts)]
    for folder, count in collections.Counter(assembly_folder(s) for s in scripts).most_common():
        lines.append("  %5d  %s" % (count, folder))
    lines += ["", "assets: %d, %.1f MB" % (len(assets), sum(sizes.values()) / 1e6), "by kind:"]
    kinds = collections.defaultdict(list)
    for path in assets:
        kinds[os.path.splitext(path)[1].lower() or "(none)"].append(sizes[path])
    for kind, values in sorted(kinds.items(), key=lambda kv: -sum(kv[1])):
        lines.append("  %6d  %8.1f MB  %s" % (len(values), sum(values) / 1e6, kind))
    lines.append("by top folder:")
    tops = collections.defaultdict(list)
    for path in assets:
        tops["/".join(path.split("/")[:3])].append(sizes[path])
    for top, values in sorted(tops.items(), key=lambda kv: -sum(kv[1]))[:25]:
        lines.append("  %6d  %8.1f MB  %s" % (len(values), sum(values) / 1e6, top))
    lines.append("in bundles: %d assets" % sum(1 for p in assets if p in bundle_of))
    lines.append("guids naming nothing in Assets (built-in or package assets): %d" % len(missing))
    open(os.path.join(out, "report.txt"), "w").write("\n".join(lines) + "\n")
    print("\n".join(lines))


if __name__ == "__main__":
    main()
