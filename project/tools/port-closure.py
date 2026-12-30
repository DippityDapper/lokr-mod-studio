#!/usr/bin/env python3
"""The game code one tool needs (workstream W), found by compiling.

While searching, every game namespace is declared, and each denied type the slice names is declared
as an empty stub in its namespace (the compiler checks method bodies only once declarations are
clean, so without stubs a denied type would hide everything the bodies need); a final compile with only the slice's namespaces lists the using
directives that would be dead in the slice (remaining.txt): the base game should drop them. Given entry files (or type names), compiles them with Unity's own C# compiler, the editor's
defines and the Unity and .NET references, and adds whatever is missing: for each "type not
found" error, the game file declaring that type (with the namespace the erroring file can see),
or, for a third-party library, a reference to that whole library. Repeats until nothing more can
be added. Each added file is recorded with the file, line and name that needed it, so the closure
can be reviewed before anything is ported.

Usage: tools/port-closure.py --slice NAME [--entry PATH_OR_TYPE ...] [--entries-file FILE]
       [--deny ASSEMBLY ...]
Writes test-output/port/<slice>/: closure.tsv (file, assembly, needed by, line, name, error),
libraries.tsv, chains.txt (each file's chain back to an entry), heavy-links.txt (the links that
brought in the most files: where to cut first), remaining.txt (errors nothing could fix) and
report.txt (counts by folder).
Needs ExportedProject/*.csproj for each assembly's defines and references (Unity writes them:
tools/port-closure.sh does it when missing); files are found on disk and placed by their nearest
.asmdef, so new files count without regenerating them.
"""
import argparse
import collections
import json
import os
import re
import subprocess
import sys
import xml.etree.ElementTree as ET

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
PROJECT = os.path.join(ROOT, "ExportedProject")
HUB_DATA = os.path.join(os.environ.get("ProgramFiles", r"C:\Program Files"), "Unity", "Hub", "Editor", "2020.3.18f1", "Editor", "Data") if sys.platform == "win32" else os.path.expanduser("~/Unity/Hub/Editor/2020.3.18f1/Editor/Data")
UNITY_DATA = next((d for d in [os.path.join(os.path.dirname(os.environ.get("UNITY", "")), "Data")] if os.environ.get("UNITY") and os.path.isdir(os.path.join(d, "Managed"))), HUB_DATA)
CSC = os.path.join(UNITY_DATA, "Tools", "Roslyn", "csc.exe" if sys.platform == "win32" else "csc")
GAME_PREFIX = "Ironhide.Legends"
NS = "{http://schemas.microsoft.com/developer/msbuild/2003}"

TYPE_DECL = re.compile(r"\b(?:class|struct|interface|enum)\s+@?([A-Za-z_]\w*)")
DELEGATE_DECL = re.compile(r"\bdelegate\s+[\w<>\[\],.\s?]+?\s+([A-Za-z_]\w*)\s*[<(]")
EXTENSION_DECL = re.compile(r"\bstatic\s+[\w<>\[\],.\s?]+?\s+([A-Za-z_]\w*)\s*(?:<[^>()]*>)?\s*\(\s*this\b")
NAMESPACE_DECL = re.compile(r"^\s*namespace\s+([\w.]+)", re.M)
USING = re.compile(r"^\s*using\s+(?:static\s+)?([\w.]+)\s*;", re.M)
ERROR = re.compile(r"^(.*?)\((\d+),\d+\): error (CS\d+): (.*)$")
QUOTED = re.compile(r"'([^']+)'")


def rel(path, start):
    """A path relative to a folder, with / between its parts on every system."""
    return os.path.relpath(path, start).replace(os.sep, "/")


def read_csproj(path):
    tree = ET.parse(path).getroot()
    name = tree.find(f".//{NS}AssemblyName").text
    defines = (tree.find(f".//{NS}DefineConstants").text or "").split(";")
    lang = tree.find(f".//{NS}LangVersion")
    compile_items = [c.get("Include").replace("\\", "/") for c in tree.iter(f"{NS}Compile")]
    hints = [h.text.replace("\\", "/") for h in tree.iter(f"{NS}HintPath")]
    projects = [p.find(f"{NS}Name").text if p.find(f"{NS}Name") is not None else os.path.splitext(os.path.basename(p.get("Include")))[0] for p in tree.iter(f"{NS}ProjectReference")]
    return {"name": name, "defines": [d for d in defines if d], "lang": lang.text if lang is not None else "latest", "files": compile_items, "hints": hints, "projects": projects}


def strip_comments(text):
    text = re.sub(r"/\*.*?\*/", "", text, flags=re.S)
    return re.sub(r"//[^\n]*", "", text)


class Index:
    def __init__(self):
        self.assemblies = {}
        self.assembly_of = {}
        self.types = collections.defaultdict(list)
        self.nested = collections.defaultdict(list)
        self.extensions = collections.defaultdict(list)
        self.namespaces_of = {}
        self.usings_of = {}
        self.all_namespaces = set()
        for name in sorted(os.listdir(PROJECT)):
            if not name.endswith(".csproj"):
                continue
            project = read_csproj(os.path.join(PROJECT, name))
            self.assemblies[project["name"]] = project
            for file in project["files"]:
                self.assembly_of[file] = project["name"]
        scripts = os.path.join(PROJECT, "Assets", "Scripts")
        for folder, _, names in os.walk(scripts):
            for name in names:
                if name.endswith(".cs"):
                    relative = rel(os.path.join(folder, name), PROJECT)
                    if relative not in self.assembly_of:
                        owner = self.asmdef_assembly(os.path.join(folder, name))
                        if owner:
                            self.assembly_of[relative] = owner
        for file, assembly in self.assembly_of.items():
            path = os.path.join(PROJECT, file)
            if not os.path.exists(path):
                continue
            text = strip_comments(open(path, encoding="utf-8-sig", errors="replace").read())
            namespaces = NAMESPACE_DECL.findall(text) or [""]
            self.namespaces_of[file] = namespaces
            self.usings_of[file] = USING.findall(text)
            for namespace in namespaces:
                parts = namespace.split(".")
                for i in range(1, len(parts) + 1):
                    if parts[0]:
                        self.all_namespaces.add(".".join(parts[:i]))
            top_indent = 1 if NAMESPACE_DECL.search(text) else 0
            for match in TYPE_DECL.finditer(text):
                line_start = text.rfind("\n", 0, match.start()) + 1
                indent = len(text[line_start:match.start()]) - len(text[line_start:match.start()].lstrip("\t "))
                if indent <= top_indent:
                    self.types[match.group(1)].append(file)
                else:
                    self.nested[match.group(1)].append(file)
            for match in DELEGATE_DECL.finditer(text):
                self.types[match.group(1)].append(file)
            for match in EXTENSION_DECL.finditer(text):
                self.extensions[match.group(1)].append(file)
        self.precompiled = sorted({h for p in self.assemblies.values() for h in p["hints"] if "/Assets/Plugins/" in h and h.endswith(".dll")})

    @staticmethod
    def asmdef_assembly(path):
        """The assembly a source file belongs to, as Unity decides: the nearest .asmdef in its folder or above."""
        folder = os.path.dirname(path)
        while folder.startswith(PROJECT) and folder != PROJECT:
            for name in os.listdir(folder):
                if name.endswith(".asmdef"):
                    return json.load(open(os.path.join(folder, name)))["name"]
            folder = os.path.dirname(folder)
        return None

    def visible(self, from_file, candidates):
        """The candidates the erroring file could use: in its own assembly or one it references, and in a namespace it can see (its own or a parent, or one it uses), all such when no namespace fits."""
        assembly = self.assembly_of.get(from_file)
        if assembly in self.assemblies:
            allowed = {assembly} | set(self.assemblies[assembly]["projects"])
            candidates = [c for c in candidates if self.assembly_of.get(c) in allowed]
        if from_file not in self.namespaces_of:
            return candidates
        own = set()
        for namespace in self.namespaces_of[from_file]:
            parts = namespace.split(".")
            own.update(".".join(parts[:i]) for i in range(len(parts) + 1))
        seen = own | set(self.usings_of.get(from_file, []))
        fitting = [c for c in candidates if any(n in seen for n in self.namespaces_of.get(c, [""]))]
        return fitting or candidates


def base_references(index):
    project = index.assemblies["Ironhide.Legends"]
    return [h for h in project["hints"] if h.startswith(UNITY_DATA.replace(os.sep, "/")) or "/Editor/Data/" in h]


def library_dll(name):
    return os.path.join(PROJECT, "Library", "ScriptAssemblies", name + ".dll")


def stub_declaration(index, file, name):
    """An empty declaration of a denied file's type, of the same kind and arity, in its namespace, with the file's nested types (empty too)."""
    text = strip_comments(open(os.path.join(PROJECT, file), encoding="utf-8-sig", errors="replace").read())
    match = re.search(r"\b(class|struct|interface|enum)\s+" + re.escape(name) + r"\b\s*(<[^>]*>)?", text)
    kind = match.group(1) if match else "class"
    generics = re.sub(r"\s+", "", match.group(2)) if match and match.group(2) else ""
    namespace = index.namespaces_of.get(file, [""])[0]
    nested = []
    for inner, files in index.nested.items():
        if file in files:
            inner_match = re.search(r"\b(class|struct|interface|enum)\s+" + re.escape(inner) + r"\b\s*(<[^>]*>)?", text)
            if inner_match:
                nested.append("public %s %s%s { }" % (inner_match.group(1), inner, re.sub(r"\s+", "", inner_match.group(2) or "")))
    declaration = "public %s %s%s { %s }" % (kind, name, generics, " ".join(nested) if kind in ("class", "struct") else "")
    return ("namespace %s { %s }" % (namespace, declaration)) if namespace else declaration


def compile_once(files, libraries, precompiled, index, out_dir, defines, lang, all_namespaces=True, stubs=()):
    stub = os.path.join(out_dir, "namespaces.cs")
    with open(stub, "w") as f:
        declared = index.all_namespaces if all_namespaces else {n for file in files for n in index.namespaces_of.get(file, []) if n}
        for namespace in sorted(declared):
            f.write("namespace " + namespace + " { }\n")
        for line in sorted(stubs):
            f.write(line + "\n")
    rsp = os.path.join(out_dir, "build.rsp")
    with open(rsp, "w") as f:
        f.write("-nologo\n-noconfig\n-nostdlib\n-t:library\n-nowarn:0169,0414,0649,0618,0612,0108,0114,0162,0168,0219,0429,0472,1998,4014,0067,0659,0661,0660,8321\n")
        f.write("-langversion:" + lang + "\n-unsafe\n-out:" + os.path.join(out_dir, "closure.dll") + "\n")
        f.write("-define:" + ";".join(defines) + "\n")
        for reference in base_references(index) + [library_dll(l) for l in sorted(libraries)] + sorted(precompiled):
            f.write('-r:"' + reference + '"\n')
        f.write('"' + stub + '"\n')
        for file in sorted(files):
            f.write('"' + os.path.join(PROJECT, file) + '"\n')
    result = subprocess.run([CSC, "@" + rsp], capture_output=True, text=True)
    errors = []
    for line in (result.stdout + result.stderr).splitlines():
        match = ERROR.match(line)
        if match:
            relative = rel(os.path.abspath(match.group(1)), PROJECT)
            errors.append((relative, int(match.group(2)), match.group(3), match.group(4)))
    return errors


def is_using_line(path, line):
    """Whether an error is on a using directive: a namespace no file of the slice declares, so the using is dead in the slice (reported, never resolved by adding files)."""
    try:
        with open(os.path.join(PROJECT, path), encoding="utf-8-sig", errors="replace") as f:
            for number, text in enumerate(f, 1):
                if number == line:
                    return text.lstrip().startswith("using ") and "=" not in text
    except OSError:
        return False
    return False


def names_in(code, message):
    quoted = [q.split("<")[0].split(".")[-1] for q in QUOTED.findall(message)]
    if code in ("CS0246", "CS0103", "CS0234", "CS0012"):
        return quoted[:1], None
    if code == "CS0616":
        return [quoted[0] + "Attribute"] if quoted else [], None
    if code == "CS1929":
        return quoted[1:2], None
    if code in ("CS1061", "CS0117", "CS0426", "CS1503", "CS0535", "CS0115", "CS0539", "CS7036", "CS1501"):
        return quoted[1:2], quoted[0] if quoted else None
    return [], None


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--slice", required=True)
    parser.add_argument("--entry", nargs="*", default=[])
    parser.add_argument("--entries-file")
    parser.add_argument("--deny", nargs="*", default=[], help="files or folders never to add (their absence is reported instead)")
    parser.add_argument("--allow", nargs="*", default=[], help="files inside denied folders that may still be added (genuinely needed data, like a battlefield's prop definitions)")
    args = parser.parse_args()
    entries = list(args.entry)
    if args.entries_file:
        entries += [l.strip() for l in open(args.entries_file) if l.strip() and not l.startswith("#")]
    index = Index()
    files, reasons = set(), {}
    for entry in entries:
        if entry.endswith(".cs"):
            relative = entry if entry.startswith("Assets/") else rel(os.path.abspath(entry), PROJECT)
            files.add(relative)
            reasons[relative] = ("(entry)", 0, "", "")
        else:
            for file in index.types.get(entry, []):
                files.add(file)
                reasons[file] = ("(entry)", 0, entry, "")
    if not files:
        sys.exit("no entry files")
    out_dir = os.path.join(ROOT, "test-output", "port", args.slice)
    os.makedirs(out_dir, exist_ok=True)
    defines = index.assemblies["Ironhide.Legends.ModTools"]["defines"]
    lang = index.assemblies["Ironhide.Legends"]["lang"]
    libraries, library_reasons, precompiled = set(), {}, set()
    denied = collections.defaultdict(set)
    stubs, stubbed_names = set(), set()
    rounds = 0
    while True:
        rounds += 1
        errors = compile_once(files, libraries, precompiled, index, out_dir, defines, lang, stubs=stubs)
        added = 0
        for path, line, code, message in errors:
            names, owner = names_in(code, message)
            if owner in stubbed_names:
                for candidate in index.types.get(owner, []):
                    if any(candidate.startswith(d) for d in args.deny):
                        denied[candidate].add((path, line))
                continue
            candidates = []
            outer = re.search(r"in the namespace '[\w.]*?(\w+)'", message) if code == "CS0234" else None
            for name in names:
                candidates += index.types.get(name, []) + (index.extensions.get(name, []) if code == "CS1061" else [])
                if code == "CS1929":
                    receiver = re.match(r"'([\w.]+)'", message)
                    candidates += [f for f in index.extensions.get(name, []) if receiver and re.search(r"\bthis\s+(?:[\w.]+\.)?" + re.escape(receiver.group(1).split(".")[-1]) + r"\b", open(os.path.join(PROJECT, f), encoding="utf-8-sig", errors="replace").read())]
                if outer and not index.types.get(name):
                    candidates += [f for f in index.nested.get(name, []) if f in index.types.get(outer.group(1), [])]
            if owner:
                candidates += index.types.get(owner, [])
            namespace = re.search(r"in the namespace '([\w.]+)'", message) if code == "CS0234" else None
            if namespace:
                exact = [c for c in candidates if namespace.group(1) in index.namespaces_of.get(c, [])]
                candidates = exact or [c for c in candidates if c in index.nested.get(names[0] if names else "", [])]
            candidates = index.visible(path, [c for c in dict.fromkeys(candidates)])
            for candidate in candidates:
                assembly = index.assembly_of.get(candidate, "?")
                if any(candidate.startswith(d) for d in args.deny) and not any(candidate.startswith(a) for a in args.allow):
                    denied[candidate].add((path, line))
                    for name in (names or [owner]):
                        if name and candidate in index.types.get(name, []) and name not in stubbed_names:
                            stubbed_names.add(name)
                            stubs.add(stub_declaration(index, candidate, name))
                            added += 1
                    continue
                if assembly.startswith(GAME_PREFIX):
                    if candidate not in files:
                        files.add(candidate)
                        reasons[candidate] = (path, line, (names or [owner])[0], code)
                        added += 1
                elif assembly != "?" and assembly not in libraries and not assembly.startswith("Lokr.") and not assembly.startswith("Assembly-CSharp"):
                    libraries.add(assembly)
                    library_reasons[assembly] = (path, line, (names or [owner])[0], code)
                    added += 1
        for path, line, code, message in errors:
            assembly = re.search(r"add a reference to assembly '([\w.]+),", message)
            if assembly:
                for dll in index.precompiled:
                    if os.path.basename(dll) == assembly.group(1) + ".dll" and dll not in precompiled:
                        precompiled.add(dll)
                        library_reasons[os.path.basename(dll)] = (path, line, assembly.group(1), code)
                        added += 1
                continue
            match = re.search(r"in the namespace '([\w.]+)'", message) or re.search(r"^The type or namespace name '([\w.]+)'", message)
            if not match:
                continue
            for dll in index.precompiled:
                if os.path.basename(dll).startswith(match.group(1).split(".")[0]) and dll not in precompiled:
                    precompiled.add(dll)
                    library_reasons[os.path.basename(dll)] = (path, line, match.group(1), code)
                    added += 1
        print("round %d: %d files, %d libraries, %d errors, %d added" % (rounds, len(files), len(libraries) + len(precompiled), len(errors), added), file=sys.stderr)
        if added == 0:
            break
    with open(os.path.join(out_dir, "closure.tsv"), "w") as f:
        f.write("file\tassembly\tneeded_by\tline\tname\terror\n")
        for file in sorted(files):
            by, line, name, code = reasons[file]
            f.write("\t".join([file, index.assembly_of.get(file, "?"), by, str(line), name, code]) + "\n")
    dead_usings = [e for e in compile_once(files, libraries, precompiled, index, out_dir, defines, lang, all_namespaces=False, stubs=stubs) if e[2] in ("CS0246", "CS0234") and is_using_line(e[0], e[1])]
    def chain(file):
        steps, seen = [], set()
        while file in reasons and file not in seen and reasons[file][0] != "(entry)":
            seen.add(file)
            steps.append("%s (%s)" % (os.path.basename(file), reasons[file][2]))
            file = reasons[file][0]
        steps.append(os.path.basename(file))
        return " <- ".join(steps)
    with open(os.path.join(out_dir, "chains.txt"), "w") as f:
        for file in sorted(files, key=lambda x: (len(chain(x)), x)):
            f.write(chain(file) + "\n")
    children = collections.defaultdict(list)
    for file, (by, _, _, _) in reasons.items():
        children[by].append(file)
    def weight(file, seen=None):
        seen = seen if seen is not None else set()
        if file in seen:
            return 0
        seen.add(file)
        return 1 + sum(weight(c, seen) for c in children.get(file, []))
    with open(os.path.join(out_dir, "heavy-links.txt"), "w") as f:
        f.write("each link (file needed by file, through a name) and how many files came in through it\n")
        links = [(weight(file), reasons[file][0], file, reasons[file][2], reasons[file][1]) for file in files if reasons[file][0] != "(entry)"]
        for count, by, file, name, line in sorted(links, reverse=True)[:80]:
            f.write("%5d  %s:%s -> %s (%s)\n" % (count, by.replace("Assets/Scripts/", ""), line, file.replace("Assets/Scripts/", ""), name))
    with open(os.path.join(out_dir, "libraries.tsv"), "w") as f:
        for library in sorted(libraries) + [os.path.basename(p) for p in sorted(precompiled)]:
            by, line, name, code = library_reasons[library]
            f.write("\t".join([library, by, str(line), name, code]) + "\n")
    with open(os.path.join(out_dir, "remaining.txt"), "w") as f:
        for path, line, code, message in errors:
            f.write("%s(%d): %s %s\n" % (path, line, code, message))
        for path, line, code, message in dead_usings:
            f.write("DEAD USING %s(%d): %s\n" % (path, line, message))
        for file, sites in sorted(denied.items(), key=lambda item: (-len(item[1]), item[0])):
            f.write("DENIED %s (needed at %d places)\n" % (file, len(sites)))
            for path, line in sorted(sites):
                f.write("    %s(%d)\n" % (path.replace("Assets/Scripts/", ""), line))
    folders = collections.Counter(os.path.dirname(f).replace("Assets/Scripts/", "") for f in files)
    with open(os.path.join(out_dir, "report.txt"), "w") as f:
        f.write("SLICE %s: %d files, %d libraries (%s), %d errors left, %d rounds\n" % (args.slice, len(files), len(libraries), ", ".join(sorted(libraries)), len(errors), rounds))
        for folder, count in folders.most_common():
            f.write("%5d  %s\n" % (count, folder))
    print(open(os.path.join(out_dir, "report.txt")).read().splitlines()[0])


if __name__ == "__main__":
    main()
