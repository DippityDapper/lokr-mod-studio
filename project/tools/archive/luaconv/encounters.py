"""Encounter Lua (encounterLogic with init and AddCinematic) -> encounter JSON plus C# hooks.

JSON shape (read by EncounterJsonLoader and CinematicJson in the game):
  {"id": name, "init": call or [calls], "cinematics": {name: [steps]}}
A call is {"Method": args} for cinematicHelper.Method, {"abilities.Method": args} for
abilitiesHelper.Method; args is [] for none, the value itself for one, the list itself when the one
argument is a Lua list, else an array. "|| value" lambdas become the value (the game reads Func
parameters lazily by their type). Instant(function) becomes {"Instant": [calls]} (locals used once
are inlined). __C(id, text) becomes {"loc": "C", "id": id, "en": text}; UnitGroup.X and Ease.X
become "X". Anything else becomes {"hook": "Class.MethodN"}, a C# method
(CinematicHelper cinematicHelper, AbilitiesHelper abilitiesHelper) -> object, at the smallest
enclosing argument or step.
"""

import copy
import os

import luaparse as L
import csharp as CS
from quests import Unsupported, strip_parens, dotted

ENUMS = ("UnitGroup", "Ease")


SIGNATURES = {
    "cinematicHelper": CS.load_signatures([CS.source("CinematicHelper.cs"), CS.source("CinematicHelperBase.cs")]),
    "abilitiesHelper": CS.load_signatures([CS.source("AbilitiesHelper.cs")]),
}


class EncounterHooks(CS.HookClass):
    """C# hooks of one encounter: values and blocks taking the encounter's helpers."""

    SIGNATURE = "public static object NAME(CinematicHelper cinematicHelper, AbilitiesHelper abilitiesHelper)"

    def __init__(self, class_name, encounter):
        self.signatures = SIGNATURES
        super().__init__(class_name)
        self.encounter = encounter

    def _scope(self):
        scope = CS.Scope(self)
        scope.params["cinematicHelper"] = "helper"
        scope.params["abilitiesHelper"] = "helper"
        return scope

    def value(self, e, purpose, summary, cs_type=None):
        """A hook returning the value of a Lua expression (a lambda's body, or an eager argument), typed for the helper parameter it is for when known."""
        scope = self._scope()
        body = "\t\treturn " + (self.t.typed(e, scope, cs_type) if cs_type else self.t.expr(e, scope)) + ";\n"
        return self._add(purpose, self.SIGNATURE, body, summary)

    def statement(self, e, purpose, summary):
        """A hook running a Lua expression for its effect (an Instant's lambda); returns null."""
        body = "\t\t" + self.t.expr(e, self._scope()) + ";\n\t\treturn null;\n"
        return self._add(purpose, self.SIGNATURE, body, summary)

    def function(self, fn, purpose, summary, cs_type=None):
        """A hook running a Lua function's statements; returns what the function returns (typed when known), else null."""
        scope = self._scope()
        scope.return_type = cs_type
        body = self.t.block(fn["body"], scope, 2)
        if not fn["body"] or fn["body"][-1]["k"] != "Return":
            body += "\t\treturn null;\n"
        return self._add(purpose, self.SIGNATURE, body, summary)

    def render(self, namespace, summary):
        text = super().render(namespace, summary)
        return text.replace("using Ironhide.Legends.Model.Metagame.Dialogs;\n", "using Ironhide.Legends.Model.Game.Units;\nusing Ironhide.Legends.Model.Game.Units.Abilities;\nusing Ironhide.Legends.Model.Metagame.Dialogs;\nusing UnityEngine;\n")


class EncounterFile:
    def __init__(self, source, class_name, encounter):
        self.tree = L.parse(source)
        self.encounter = encounter
        self.hooks = EncounterHooks(class_name, encounter)
        self.notes = []
        self.data = {"id": encounter}

    def convert(self):
        body = self.tree["body"]
        logic = None
        cinematics = {}
        for st in body:
            if st["k"] == "Local" and len(st["names"]) == 1 and st["values"] and L.unparse(st["values"][0]) == "encounterHelper.CreateEncounterLogic()":
                logic = st["names"][0]
                self.hooks.aliases[logic] = "cinematicHelper.EncounterLogic()"
                continue
            if st["k"] == "Return" and logic and len(st["values"]) == 1 and L.unparse(st["values"][0]) == logic:
                continue
            if st["k"] == "Assign" and logic and len(st["targets"]) == 1 and L.unparse(st["targets"][0]) == logic + ".init":
                fn = strip_parens(st["values"][0])
                if fn["k"] != "Function" or fn["params"]:
                    raise Unsupported("init is not a function without parameters")
                self.data["init"] = self.block(fn, "Init", "The encounter's init.")
                continue
            if st["k"] == "ExprStat" and st["expr"]["k"] == "Call" and logic and dotted(st["expr"]["func"]) == logic + ".AddCinematic":
                args = st["expr"]["args"]
                if len(args) != 2 or args[0]["k"] != "String":
                    raise Unsupported("AddCinematic without a literal name")
                cinematic = strip_parens(args[1])
                if cinematic["k"] != "Call" or dotted(cinematic["func"]) != "cinematicHelper.Cinematic" or len(cinematic["args"]) != 1 or strip_parens(cinematic["args"][0])["k"] != "Table":
                    raise Unsupported("AddCinematic of something other than cinematicHelper.Cinematic({steps})")
                name = args[0]["value"]
                if name in cinematics:
                    raise Unsupported("cinematic " + name + " added twice")
                cinematics[name] = [self.arg(i["value"], "Step", "A cinematic step.") for i in self.items(strip_parens(cinematic["args"][0]))]
                continue
            raise Unsupported("unexpected top-level statement: " + L.unparse(st)[:120] if st["k"] != "Local" else "unexpected local")
        if logic is None:
            raise Unsupported("no encounterHelper.CreateEncounterLogic()")
        self.data["cinematics"] = cinematics
        return self.data

    @staticmethod
    def items(table):
        if any(i["k"] != "Item" for i in table["items"]):
            raise Unsupported("keyed table")
        return table["items"]

    def arg(self, e, purpose, summary, cs_type=None):
        """An argument or step: its JSON value, or a hook for it when it can't be written as JSON (typed for its parameter when known)."""
        e = strip_parens(e)
        try:
            return self.value(e)
        except Unsupported:
            inner = cs_type[len("Func<"):-1] if cs_type and cs_type.startswith("Func<") and len(CS.split_generic(cs_type[len("Func<"):-1])) == 1 else None
            if e["k"] == "Lambda" and not e["params"]:
                return {"hook": self.hooks.value(e["body"], "Value", "A value read when the helper needs it.", inner)}
            if e["k"] == "Function" and not e["params"]:
                return {"hook": self.hooks.function(e, "Function", "A function the helper calls.", inner)}
            return {"hook": self.hooks.value(e, purpose, summary, None if inner else cs_type)}

    def block(self, fn, purpose, summary):
        """Calls run in order (an Instant's or init's function): one call, an array of calls, or a hook."""
        try:
            calls = self.calls(fn)
            return calls[0] if len(calls) == 1 else calls
        except Unsupported:
            if fn["k"] == "Lambda":
                return {"hook": self.hooks.statement(fn["body"], purpose, summary)}
            return {"hook": self.hooks.function(fn, purpose, summary)}

    def calls(self, fn):
        if fn["k"] == "Lambda":
            if fn["params"]:
                raise Unsupported("lambda with parameters")
            return [self.call_value(fn["body"])]
        if fn["params"]:
            raise Unsupported("function with parameters")
        body = self.inline_locals(fn["body"])
        out = []
        for st in body:
            if st["k"] != "ExprStat":
                raise Unsupported("statement " + st["k"])
            out.append(self.call_value(st["expr"]))
        return out

    @staticmethod
    def inline_locals(body):
        """Statements with each single-name local that is used exactly once substituted into its use."""
        body = copy.deepcopy(body)
        changed = True
        while changed:
            changed = False
            for i, st in enumerate(body):
                if st["k"] != "Local" or len(st["names"]) != 1 or len(st["values"]) != 1:
                    continue
                name = st["names"][0]
                uses = [n for later in body[i + 1:] for n in L.walk(later) if n.get("k") == "Name" and n["name"] == name]
                if len(uses) != 1:
                    raise Unsupported("local " + name + " used " + str(len(uses)) + " times")
                target = uses[0]
                value = copy.deepcopy(st["values"][0])
                target.clear()
                target.update(value)
                del body[i]
                changed = True
                break
        return body

    def call_value(self, e):
        e = strip_parens(e)
        if e["k"] != "Call":
            raise Unsupported("not a call: " + L.unparse(e)[:80])
        return self.value(e)

    def value(self, e):
        """The JSON for a Lua expression; Unsupported when it isn't a helper call, literal, list, text or enum."""
        e = strip_parens(e)
        k = e["k"]
        if k == "String":
            return e["value"]
        if k == "Number":
            return e["value"]
        if k == "Bool":
            return e["value"]
        if k == "Nil":
            return None
        if k == "Unary" and e["op"] == "-" and e["operand"]["k"] == "Number":
            return -e["operand"]["value"]
        if k == "Lambda":
            if e["params"]:
                raise Unsupported("lambda with parameters")
            return self.value(e["body"])
        if k == "Table":
            return [self.value(i["value"]) for i in self.items(e)]
        if k == "Index" and e.get("dot") and e["obj"]["k"] == "Name" and e["obj"]["name"] in ENUMS:
            return e["key"]["value"]
        if k == "Call":
            return self.call(e)
        raise Unsupported(L.unparse(e)[:80])

    @staticmethod
    def canonical(obj, method):
        """The C# method name MoonSharp reaches: exact, else the one matching regardless of case."""
        sigs = SIGNATURES.get(obj, {})
        if method in sigs:
            return method
        return next((name for name in sigs if name.lower() == method.lower()), method)

    def call(self, e):
        func = e["func"]
        args = e["args"]
        if func["k"] == "Name" and func["name"] == "__C":
            if len(args) != 2 or args[0]["k"] != "Number" or args[1]["k"] != "String":
                raise Unsupported("__C without literal id and text")
            return {"loc": "C", "id": args[0]["value"], "en": args[1]["value"]}
        if func["k"] == "Index" and func.get("dot") and func["key"]["value"] == "GetUnit" and not args:
            inner = strip_parens(func["obj"])
            if inner["k"] == "Call" and dotted(inner["func"]) == "cinematicHelper.FindCinematicUnit":
                return self.value(inner)
        name = dotted(func)
        if name is None or "." not in name:
            raise Unsupported("call " + L.unparse(func)[:60])
        obj, method = name.split(".", 1)
        if "." in method:
            raise Unsupported("call " + name)
        method = self.canonical(obj, method)
        if obj == "abilitiesHelper":
            key = "abilities." + method
        elif obj == "cinematicHelper":
            key = method
        else:
            raise Unsupported("call " + name)
        if method == "Instant":
            if len(args) != 1:
                raise Unsupported("Instant with " + str(len(args)) + " arguments")
            return {"Instant": self.block(strip_parens(args[0]), "Instant", "An instant step's calls.")}
        if method in ("Wrap", "WaitUntil"):
            if len(args) != 1:
                raise Unsupported(method + " with " + str(len(args)) + " arguments")
            fn = strip_parens(args[0])
            if fn["k"] == "Lambda" and not fn["params"]:
                return {method: self.arg(fn["body"], method, "What " + method + " reads when it plays.")}
            return {method: {"hook": self.hooks.function(fn, method, "What " + method + " runs when it plays.")}}
        sig = self.hooks.t.signature(obj + "." + method, len(args))
        types = [t for t, _o in sig[1]] if sig is not None else []
        owner, self.hooks.t.table_owner = self.hooks.t.table_owner, obj
        try:
            converted = [self.arg(a, "Value", "An argument.", types[i] if i < len(types) else None) for i, a in enumerate(args)]
        finally:
            self.hooks.t.table_owner = owner
        if not converted:
            return {key: []}
        if len(converted) == 1:
            return {key: converted[0]}
        return {key: converted}
