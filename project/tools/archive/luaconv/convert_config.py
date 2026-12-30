#!/usr/bin/env python3
"""Converts the balance config (configs/Config.txt, `return { ... }`) to JSON plus a C# hook class.

Usage: tools/archive/luaconv/convert_config.py <Config.txt> --json FILE --cs FILE --namespace NS [--dry-run]

Nested tables become JSON objects. A `|| value` whose value is a literal or a list of literals
becomes that value; any other function (a formula, a dice roll, a chance, a function of a hero)
becomes {"hook": "BalanceConfig.<Path>"}, a public static method of the C# class. The game builds
the same Lua table from the JSON (ConfigJsonLoader), so every reader keeps calling config.a.b().
"""

import argparse
import json
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))

import luaparse as L  # noqa: E402
import csharp as CS  # noqa: E402
from quests import Unsupported, strip_parens  # noqa: E402

CLASS = "BalanceConfig"

PARAM_TYPES = {"roster.xpGained": ["Hero"]}


class ConfigHooks(CS.HookClass):
    """The config's formulas as static methods named after their path."""

    def formula(self, path, fn):
        scope = CS.Scope(self)
        types = PARAM_TYPES.get(path, [])
        for i, p in enumerate(fn["params"]):
            scope.params[p] = "value"
            if i >= len(types):
                scope.object_locals.add(p)
        name = "".join(part[:1].upper() + part[1:] for part in path.split("."))
        params = ", ".join((types[i] if i < len(types) else "object") + " " + CS.ident(p) for i, p in enumerate(fn["params"]))
        if fn["k"] == "Lambda":
            body = "\t\treturn " + (self.t.cond(fn["body"], scope) if self.t.boolish(fn["body"], scope) else self.t.expr(fn["body"], scope)) + ";\n"
        else:
            body = self.t.block(fn["body"], scope, 2)
        self.methods.append((name, "public static object " + name + "(" + params + ")", body, "config." + path + "."))
        return CLASS + "." + name


def literal(e):
    e = strip_parens(e)
    if e["k"] in ("Number", "String", "Bool"):
        return e["value"]
    if e["k"] == "Unary" and e["op"] == "-" and e["operand"]["k"] == "Number":
        return -e["operand"]["value"]
    if e["k"] == "Table" and all(i["k"] == "Item" for i in e["items"]):
        return [literal(i["value"]) for i in e["items"]]
    raise Unsupported("not a literal")


def convert(table, path, hooks):
    out = {}
    for item in table["items"]:
        if item["k"] != "Field" or not item.get("named"):
            raise Unsupported("config table entry without a name under " + (path or "the root"))
        key = item["key"]["value"]
        full = path + "." + key if path else key
        value = strip_parens(item["value"])
        if value["k"] == "Table":
            out[key] = convert(value, full, hooks)
        elif value["k"] in ("Lambda", "Function"):
            try:
                if value["k"] != "Lambda" or value["params"]:
                    raise Unsupported("function")
                out[key] = literal(value["body"])
            except Unsupported:
                out[key] = {"hook": hooks.formula(full, value)}
        else:
            raise Unsupported("config value " + full + " is not a function or table")
    return out


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("config")
    ap.add_argument("--json", required=True)
    ap.add_argument("--cs", required=True)
    ap.add_argument("--namespace", required=True)
    ap.add_argument("--dry-run", action="store_true")
    args = ap.parse_args()
    tree = L.parse(open(args.config, encoding="utf-8-sig").read())
    body = tree["body"]
    if len(body) != 1 or body[0]["k"] != "Return" or strip_parens(body[0]["values"][0])["k"] != "Table":
        raise SystemExit("REFUSED " + args.config + ": not `return { ... }`")
    hooks = ConfigHooks(CLASS)
    data = convert(strip_parens(body[0]["values"][0]), "", hooks)
    if not args.dry_run:
        os.makedirs(os.path.dirname(args.json), exist_ok=True)
        with open(args.json, "w", encoding="utf-8") as f:
            json.dump(data, f, indent="\t", ensure_ascii=False)
            f.write("\n")
        os.makedirs(os.path.dirname(args.cs), exist_ok=True)
        with open(args.cs, "w", encoding="utf-8") as f:
            f.write(hooks.render(args.namespace, "The balance config's formulas (" + os.path.basename(args.json) + "), converted from Lua."))
    print("CONVERTED %s -> %d hook(s)" % (os.path.relpath(args.config), len(hooks.methods)))


if __name__ == "__main__":
    main()
