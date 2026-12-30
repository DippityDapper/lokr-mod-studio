#!/usr/bin/env python3
"""Converts data-shaped Lua (loot tables, items, map modifiers, custom data) to JSON plus C# hooks.

Usage: tools/archive/luaconv/convert_data.py <lua file> --kind loottables|items|mapmodifiers|custom --json FILE --cs DIR --namespace NS [--dry-run]

File shapes:
  loottables    `return { {id = ..., items = {...}}, ... }`        -> [ {...}, ... ]
  items         `itemsHelper.RegisterItem(id, {...})` statements    -> {id: {...}, ...}
  mapmodifiers  `modifiersHelper.RegisterMapModifier(id, {...})`    -> {id: {...}, ...}
  custom        `custom.<name> = {...}` statements                  -> {name: {...}, ...}
Values: literals, lists and keyed tables as JSON; `|| literal` as the literal for loot quantities
(the game wraps them back into functions) and {"lazy": literal} elsewhere; any other function as
{"hook": "Class.Method"}, a public static method of the file's C# class, with parameters typed by
the field (FIELD_PARAMS); `config.a.b()` read at load as {"config": "a.b"}. Lua function declarations (`function custom.a.b(...)`) are refused.
"""

import argparse
import json
import os
import re
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))

import luaparse as L  # noqa: E402
import csharp as CS  # noqa: E402
from quests import Unsupported, strip_parens, dotted, call_name  # noqa: E402

FIELD_PARAMS = {
    "mapUseHandler": ("void", ["ItemInstance", "Hero"]),
    "mapCanUseOnTarget": ("bool", ["ItemInstance", "Hero"]),
}

EVENT_PARAMS = ("void", ["AbilityContext", "MapHeroModifierInstance"])

REGISTER = {"items": "itemsHelper.RegisterItem", "mapmodifiers": "modifiersHelper.RegisterMapModifier"}


class DataHooks(CS.HookClass):
    """A data file's functions as static methods named after their path."""

    def render(self, namespace, summary):
        return super().render(namespace, summary).replace("using Ironhide.Legends.Model.Metagame.Heroes;\n", "using Ironhide.Legends.Model.Metagame.Heroes;\nusing Ironhide.Legends.Model.Metagame.Inventory;\n")

    def function(self, path, fn, field, in_events):
        ret, types = EVENT_PARAMS if in_events else FIELD_PARAMS.get(field, ("object", []))
        scope = CS.Scope(self)
        for i, p in enumerate(fn["params"]):
            scope.params[p] = "value"
            if i >= len(types) or types[i] == "object":
                scope.object_locals.add(p)
        name = "".join(part[:1].upper() + part[1:] for part in re.split(r"[^A-Za-z0-9]+", path) if part)
        params = ", ".join((types[i] if i < len(types) else "object") + " " + CS.ident(p) for i, p in enumerate(fn["params"]))
        if fn["k"] == "Lambda":
            if ret == "void":
                body = "\t\t" + self.t.expr(fn["body"], scope) + ";\n"
            else:
                body = "\t\treturn " + (self.t.cond(fn["body"], scope) if ret == "bool" else self.t.expr(fn["body"], scope)) + ";\n"
        else:
            body = self.t.block(fn["body"], scope, 2)
        self.methods.append((name, "public static " + ret + " " + name + "(" + params + ")", body, path + "."))
        return self.class_name + "." + name


def literal(e):
    e = strip_parens(e)
    if e["k"] in ("Number", "String", "Bool"):
        return e["value"]
    if e["k"] == "Unary" and e["op"] == "-" and e["operand"]["k"] == "Number":
        return -e["operand"]["value"]
    raise Unsupported("not a literal: " + L.unparse(e)[:60])


def value(e, path, field, hooks, kind, events=False, in_events=False):
    """JSON for a Lua value; `events` when e is an events table, `in_events` when e sits in one (its functions are event handlers)."""
    e = strip_parens(e)
    if e["k"] == "Table":
        if all(i["k"] == "Item" for i in e["items"]):
            return [value(i["value"], path + "." + str(n + 1), None, hooks, kind) for n, i in enumerate(e["items"])]
        out = {}
        for i in e["items"]:
            if i["k"] != "Field" or not i.get("named"):
                raise Unsupported("mixed table at " + path)
            key = i["key"]["value"]
            out[key] = value(i["value"], path + "." + key, key, hooks, kind, events=key == "events", in_events=events)
        return out
    if e["k"] in ("Lambda", "Function"):
        if e["k"] == "Lambda" and not e["params"]:
            try:
                constant = literal(e["body"])
                return constant if (kind == "loottables" and field == "quantity") else {"lazy": constant}
            except Unsupported:
                pass
        return {"hook": hooks.function(path, e, field, in_events)}
    name = call_name(e)
    if name and name.startswith("config.") and not e["args"]:
        return {"config": name[len("config."):]}
    return literal(e)


def convert(tree, kind, hooks):
    body = tree["body"]
    if kind == "loottables":
        if len(body) != 1 or body[0]["k"] != "Return" or strip_parens(body[0]["values"][0])["k"] != "Table":
            raise Unsupported("not `return { ... }`")
        tables = strip_parens(body[0]["values"][0])
        out = []
        for i in tables["items"]:
            out.append(value(i["value"], "table", None, hooks, kind))
        return out
    out = {}
    for st in body:
        if kind in REGISTER and st["k"] == "ExprStat" and call_name(st["expr"]) == REGISTER[kind]:
            args = st["expr"]["args"]
            if len(args) != 2 or args[0]["k"] != "String":
                raise Unsupported("line %d: register call without a literal id" % st["line"])
            out[args[0]["value"]] = value(args[1], args[0]["value"], None, hooks, kind)
            continue
        if kind == "custom" and st["k"] == "Assign" and len(st["targets"]) == 1 and (dotted(st["targets"][0]) or "").startswith("custom.") and (dotted(st["targets"][0]) or "").count(".") == 1:
            name = dotted(st["targets"][0])[len("custom."):]
            out[name] = value(st["values"][0], name, None, hooks, kind)
            continue
        raise Unsupported("line %d: statement %s" % (st["line"], st["k"]))
    return out


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("lua")
    ap.add_argument("--kind", required=True, choices=["loottables", "items", "mapmodifiers", "custom"])
    ap.add_argument("--json", required=True)
    ap.add_argument("--cs", required=True)
    ap.add_argument("--namespace", required=True)
    ap.add_argument("--dry-run", action="store_true")
    args = ap.parse_args()
    name = os.path.splitext(os.path.basename(args.lua))[0]
    class_name = name[:1].upper() + name[1:]
    hooks = DataHooks(class_name)
    try:
        data = convert(L.parse(open(args.lua, encoding="utf-8-sig").read()), args.kind, hooks)
    except (Unsupported, ValueError, KeyError) as reason:
        print("REFUSED %s: %s" % (os.path.relpath(args.lua), reason))
        return
    if not args.dry_run:
        os.makedirs(os.path.dirname(args.json), exist_ok=True)
        with open(args.json, "w", encoding="utf-8") as f:
            json.dump(data, f, indent="\t", ensure_ascii=False)
            f.write("\n")
        if hooks.methods:
            os.makedirs(args.cs, exist_ok=True)
            with open(os.path.join(args.cs, class_name + ".cs"), "w", encoding="utf-8") as f:
                f.write(hooks.render(args.namespace, "Behaviour for " + name + " (" + os.path.basename(args.json) + "), converted from Lua."))
    print("CONVERTED %s -> %d hook(s)" % (os.path.relpath(args.lua), len(hooks.methods)))


if __name__ == "__main__":
    main()
