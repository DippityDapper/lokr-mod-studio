"""Transpiles the Lua inside content callbacks into C# hook methods for a [ContentHooks] class. Covers the subset the
game's content uses (helper calls, locals, if/else, numeric for, and/or idioms, table literals); the C# compiler
checks the result, and anything it rejects is fixed by hand.

Mapping: cinematicMapHelper -> Map, config.a.b() -> Config("a.b"), helper.PriorityAndSlots -> PriorityAndSlots,
__D/__R/__N(id, text) -> Text("D", id, text), d.data.k -> d.data["k"], d.challenge.heroesSuccess -> a DiceChallenge
cast, quest -> Quest("<id>"), `a and b or c` -> a ternary, `x == nil` -> null checks, print -> Debug.Log.
"""
import os
import re
import luaparse as L

CHALLENGE_MEMBERS = {"heroesSuccess", "heroesFailure", "heroesContributing", "diceResults", "requirementFunc"}
BOOL_CALL = re.compile(r"\.(Has\w*|Is\w*|Contains|InList|RandomChance|Check\w*|Matches\w*|Can\w*)$")
CS_KEYWORDS = {"params", "object", "string", "event", "base", "class", "default", "operator", "out", "ref", "in", "is",
               "as", "new", "this", "lock", "fixed", "checked", "decimal", "char", "float", "double", "int", "long",
               "short", "byte", "bool", "void", "var", "internal", "public", "private", "protected", "static", "switch",
               "case", "try", "catch", "finally", "throw", "using", "namespace", "struct", "enum", "interface", "delegate"}


FLOAT_ARGS = {"cinematicMapHelper." + m for m in ("RandomChance", "Sleep", "ShakeCamera", "ShakeCameraInstant")}

LIST_ARGS = {"cinematicMapHelper.Sequence": "CinematicItem"}

DATA_TYPES = {"hero": "Hero"}

ASSIGN_TYPES = {"encounters": "List<string>"}

KNOWN_GLOBALS = {"cinematicMapHelper", "dialogs", "config", "helper", "table", "math", "string", "print", "dice"}


def strip(e):
    while e["k"] == "Paren":
        e = e["expr"]
    return e


def reindent(body, depth):
    """Re-indents C# lines by brace depth (braces inside string literals ignored)."""
    out = []
    for line in body.strip("\n").split("\n"):
        text = line.strip()
        if not text:
            out.append("")
            continue
        code = re.sub(r'"(\\.|[^"\\])*"', '""', text)
        leading = len(code) - len(code.lstrip("}"))
        out.append("\t" * max(depth - leading if code.startswith("}") else depth, 0) + text)
        depth += code.count("{") - code.count("}")
    return "\n".join(out)


FIELD_DELEGATES = {"AbilityEnd": "Action<Unit>", "onAction": "Action", "onHit": "Action", "onReached": "Action", "quantity": "Func<int>"}

OBJECT_METHODS = {"GetObject", "RandomItem"}

NUMERIC_CONVERT = {"float": "ToSingle", "int": "ToInt32", "double": "ToDouble"}


def is_script_type(cs_type):
    """Whether a C# type is the Lua interpreter's (a Lua-only overload)."""
    return re.search(r"\b(Table|Closure|DynValue|Script|CallbackArguments)\b", cs_type) is not None


def split_generic(text):
    """Comma-separated type arguments, generic commas kept."""
    parts, depth, current = [], 0, ""
    for ch in text:
        depth += ch == "<"
        depth -= ch == ">"
        if ch == "," and depth == 0:
            parts.append(current.strip())
            current = ""
        else:
            current += ch
    return parts + ([current.strip()] if current.strip() else [])


def qualify(cs_type):
    """A parameter type usable in hooks without extra usings."""
    cs_type = re.sub(r"\bIList\b(?!<)", "System.Collections.IList", cs_type)
    return re.sub(r"\b(Color|Vector2|Vector3|GameObject|Transform)\b", r"UnityEngine.\1", cs_type)


DICTIONARY_MEMBERS = ("temporal", "parameters")

CONTEXT_KEY_TYPES = {"QS": "MapQuestStatus", "NODE": "MapNode", "numberOfSuccess": "int", "challengeSuccess": "bool", "loot": "int"}

METHOD_ARG_TYPES = {"SetFloat": [None, "float"], "SetInt": [None, "int"]}


def load_signatures(paths):
    """Public method signatures from C# sources: name -> [(return type, [(param type, optional)])]."""
    sigs = {}
    for path in paths:
        src = open(path, encoding="utf-8").read()
        for m in re.finditer(r"public (?:new |static |override |virtual )*([\w.<>,\[\] ]+?) (\w+)\(([^)]*)\)", src):
            ret, name, params = m.group(1).strip(), m.group(2), m.group(3)
            types = []
            for raw in split_generic(params):
                decl = raw.split("=")[0].strip()
                types.append((qualify(decl.rsplit(" ", 1)[0].strip()), "=" in raw))
            sigs.setdefault(name, []).append((ret, types))
    return sigs


SCRIPTS_ROOT = os.environ.get("LUACONV_SCRIPTS") or os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "..", "ExportedProject", "Assets", "Scripts")

def source(name):
    """The game's C# file of this name, wherever it is under Assets/Scripts now (the assemblies were split after K7)."""
    for d, _, fs in sorted(os.walk(SCRIPTS_ROOT)):
        if name in fs:
            return os.path.join(d, name)
    raise FileNotFoundError(name + " under " + SCRIPTS_ROOT)



MAP_SIGNATURES = {"cinematicMapHelper": load_signatures([source("CinematicMapHelper.cs"), source("CinematicHelperBase.cs")])}


def ident(name):
    return "@" + name if name in CS_KEYWORDS else name


def cs_string(value):
    return '"' + value.replace("\\", "\\\\").replace('"', '\\"').replace("\n", "\\n").replace("\r", "\\r").replace("\t", "\\t") + '"'


class Scope:
    def __init__(self, hooks, params=None, quest=None):
        self.hooks = hooks
        self.params = dict(params or {})
        self.quest = quest
        self.locals = set()
        self.lists = set()
        self.object_locals = set()
        self.local_types = {}
        self.renames = {}
        self.return_type = None

    def child(self):
        s = Scope(self.hooks, self.params, self.quest)
        s.locals = set(self.locals)
        s.lists = self.lists
        s.object_locals = set(self.object_locals)
        s.local_types = dict(self.local_types)
        s.renames = dict(self.renames)
        s.return_type = self.return_type
        return s


class Transpiler:
    def __init__(self, hooks):
        self.hooks = hooks
        self.signatures = getattr(hooks, "signatures", {})
        self.table_owner = None

    # ---------- expressions

    def boolish(self, e, scope):
        while e["k"] == "Paren":
            e = e["expr"]
        k = e["k"]
        if k == "Bool":
            return True
        if k == "Unary" and e["op"] == "not":
            return True
        if k == "Binary" and e["op"] in ("==", "~=", "!=", "<", ">", "<=", ">="):
            return True
        if k == "Binary" and e["op"] in ("and", "or"):
            return self.boolish(e["left"], scope) and self.boolish(e["right"], scope)
        if k == "Call":
            text = L.unparse(e["func"])
            if BOOL_CALL.search(text) or (e["func"]["k"] == "Name" and e["func"]["name"] in scope.params and scope.params[e["func"]["name"]] == "tag"):
                return True
        return False

    def cond(self, e, scope):
        """A C# bool for a Lua condition (Lua truthiness for non-bool values)."""
        if self.boolish(e, scope):
            return self.expr(e, scope)
        return "Truthy(" + self.expr(e, scope) + ")"

    def expr(self, e, scope):
        k = e["k"]
        if k == "Number":
            text = e["text"]
            if re.fullmatch(r"\d+", text):
                return text
            return repr(float(e["value"])) if not text.lower().startswith("0x") else str(e["value"])
        if k == "String":
            return cs_string(e["value"])
        if k == "Nil":
            return "null"
        if k == "Bool":
            return "true" if e["value"] else "false"
        if k == "Paren":
            return "(" + self.expr(e["expr"], scope) + ")"
        if k == "Name":
            return self.name(e["name"], scope)
        if k == "Index":
            return self.index(e, scope)
        if k == "Call":
            return self.call(e, scope)
        if k == "MethodCall":
            return self.expr(e["obj"], scope) + "." + e["name"] + "(" + ", ".join(self.expr(a, scope) for a in e["args"]) + ")"
        if k == "Unary":
            if e["op"] == "not":
                return "!(" + self.cond(e["operand"], scope) + ")"
            if e["op"] == "#":
                return self.expr(e["operand"], scope) + ".Count"
            return "-" + self.expr(e["operand"], scope)
        if k == "Binary":
            return self.binary(e, scope)
        if k == "Table":
            return self.table(e, scope)
        if k == "Lambda":
            inner = scope.child()
            for p in e["params"]:
                inner.params[p] = "tag" if len(e["params"]) == 1 and p == "t" else "value"
            return "(" + ", ".join(ident(p) for p in e["params"]) + ") => " + (self.cond(e["body"], inner) if self.boolish(e["body"], inner) else self.expr(e["body"], inner))
        if k == "Function":
            inner = scope.child()
            for p in e["params"]:
                inner.params[p] = "value"
            return "(" + ", ".join(ident(p) for p in e["params"]) + ") =>\n{\n" + self.block(e["body"], inner, 1) + "}"
        raise ValueError("can't transpile " + k)

    def name(self, name, scope):
        if name == "Color" and name not in scope.locals:
            return "UnityEngine.Color"
        if name == "helper" and name not in scope.locals and name not in scope.params:
            return "QuestHelper"
        if name == "cinematicMapHelper":
            return "Map"
        if name == "dialogs":
            return "Dialogs"
        if scope.quest is not None and name == scope.quest["$var"]:
            return "Quest(" + cs_string(scope.quest.get("id", "")) + ")"
        if name in scope.renames and name not in scope.locals:
            return scope.renames[name]
        if name in scope.params or name in scope.locals:
            return ident(name)
        if name in self.hooks.functions and name not in scope.params and name not in scope.locals:
            return ident(name)
        if name in self.hooks.aliases and name not in scope.params and name not in scope.locals:
            return self.hooks.aliases[name]
        if name in self.hooks.dialogs:
            return "Dialog(" + cs_string(name) + ")"
        if name in self.hooks.statics:
            return name
        return ident(name)

    def index(self, e, scope):
        if e.get("dot"):
            key = e["key"]["value"]
            dotted = self.dotted(e)
            if dotted and dotted.startswith("config."):
                return "Config(" + cs_string(dotted[len("config."):]) + ")"
            obj = e["obj"]
            obj_dotted = self.dotted(obj)
            if obj_dotted and obj_dotted.count(".") == 2 and obj_dotted.split(".")[0] in scope.params and obj_dotted.split(".")[1] == "data" and obj_dotted.split(".")[2] in DATA_TYPES:
                return "((" + DATA_TYPES[obj_dotted.split(".")[2]] + ")" + self.expr(obj, scope) + ")." + key
            if obj["k"] == "Index" and obj.get("dot") and obj["key"]["value"] == "config":
                raise ValueError("Lua table navigation (" + (obj_dotted or "...") + "." + key + ")")
            if obj["k"] == "Index" and obj.get("dot") and obj["key"]["value"] in DICTIONARY_MEMBERS:
                return self.expr(obj, scope) + "[" + cs_string(key) + "]"
            if obj_dotted and obj_dotted.endswith(".data") and obj_dotted.count(".") == 1 and obj_dotted.split(".")[0] in scope.params:
                return self.expr(obj, scope) + "[" + cs_string(key) + "]"
            if obj_dotted and obj_dotted.endswith(".challenge") and obj_dotted.count(".") == 1 and obj_dotted.split(".")[0] in scope.params:
                if key in CHALLENGE_MEMBERS:
                    return "((DiceChallenge)" + self.expr(obj, scope) + ")." + key
                if key == "result":
                    return self.expr(obj, scope) + ".Result"
            if obj_dotted and scope.quest is not None and obj_dotted == scope.quest["$var"] + ".results":
                return self.expr(obj, scope) + "[" + cs_string(key) + "]"
            if obj["k"] == "Name" and obj["name"] in scope.params and scope.params[obj["name"]] == "dict":
                return ident(obj["name"]) + "[" + cs_string(key) + "]"
            return self.expr(obj, scope) + "." + key
        return self.expr(e["obj"], scope) + "[" + self.expr(e["key"], scope) + "]"

    @staticmethod
    def dotted(e):
        if e["k"] == "Name":
            return e["name"]
        if e["k"] == "Index" and e.get("dot"):
            base = Transpiler.dotted(e["obj"])
            return base + "." + e["key"]["value"] if base else None
        return None

    def call(self, e, scope):
        func = e["func"]
        args = e["args"]
        fname = self.dotted(func)
        if fname and fname.startswith("config.") and not args:
            return "Config(" + cs_string(fname[len("config."):]) + ")"
        if fname == "helper.PriorityAndSlots":
            return "PriorityAndSlots(" + ", ".join(self.expr(a, scope) for a in args) + ")"
        if fname == "print":
            return "UnityEngine.Debug.Log(" + " + \" \" + ".join("(" + self.expr(a, scope) + ")" for a in args) + ")"
        if fname == "table.insert" and len(args) == 2:
            return self.expr(args[0], scope) + ".Add(" + self.expr(args[1], scope) + ")"
        if fname == "__C" and getattr(self.hooks, "encounter", None):
            return "new Ironhide.Localization.LocalizationFunctionsCombat(" + cs_string(self.hooks.encounter) + ").__C(" + ", ".join(self.expr(a, scope) for a in args) + ")"
        if fname in ("__D", "__R", "__N", "__C"):
            return "Text(" + cs_string(fname[2:]) + ", " + ", ".join(self.expr(a, scope) for a in args) + ")"
        if func["k"] == "Index" and func.get("dot") and func["key"]["value"] == "GetObject" and len(args) == 1 and args[0]["k"] == "String" and args[0]["value"] in CONTEXT_KEY_TYPES:
            return "((" + CONTEXT_KEY_TYPES[args[0]["value"]] + ")" + self.expr(func, scope) + "(" + self.expr(args[0], scope) + "))"
        if fname in ("string.lower", "string.upper") and len(args) == 1:
            return "TextOf(" + self.expr(args[0], scope) + ").To" + ("Lower" if fname.endswith("lower") else "Upper") + "Invariant()"
        if fname == "Color.__new":
            return "new UnityEngine.Color(" + ", ".join("(float)(" + self.expr(a, scope) + ")" for a in args) + ")"
        if fname == "tostring" and len(args) == 1:
            return "TextOf(" + self.expr(args[0], scope) + ")"
        if fname == "dice":
            return "Ironhide.Legends.Utils.Util.DiceRoll(" + ", ".join(self.expr(a, scope) for a in args) + ")"
        if fname in ("cinematicMapHelper.challenge", "cinematicMapHelper.Challenge"):
            return "Map.Challenge(" + ", ".join(self.typed(a, scope, "IDictionary<string, object>") for a in args) + ")"
        if fname and fname.split(".", 1)[-1] in ("Wrap", "WaitUntil") and fname.split(".", 1)[0] in ("cinematicMapHelper", "cinematicHelper") and len(args) == 1:
            return fname.split(".", 1)[1] + "(" + self.typed(args[0], scope, "Func<CinematicItem>" if fname.endswith("Wrap") else "Func<bool>") + ")"
        if fname in ("cinematicMapHelper.Instant", "cinematicHelper.Instant"):
            return "Instant(" + ", ".join(self.expr(a, scope) for a in args) + ")"
        if fname and fname.endswith(".RandomItem") and len(args) == 1 and strip(args[0])["k"] == "Name" and scope.local_types.get(strip(args[0])["name"], "").startswith("List<"):
            element = scope.local_types[strip(args[0])["name"]][len("List<"):-1]
            return "((" + element + ")" + self.expr(func, scope) + "(" + self.expr(args[0], scope) + "))"
        signature = self.signature(fname, len(args))
        if signature is not None and len(signature[1]) < len(args):
            if not all(strip(a)["k"] in ("Number", "String", "Bool", "Nil") for a in args[len(signature[1]):]):
                signature = None
            else:
                args = args[:len(signature[1])]
        if signature is not None:
            owner, self.table_owner = self.table_owner, fname.split(".", 1)[0]
            try:
                return self._typed_call(func, fname, args, signature, scope)
            finally:
                self.table_owner = owner
        return self._untyped_call(func, fname, args, signature, scope)

    def _typed_call(self, func, fname, args, signature, scope):
        if True:
            injected = "LuaScript, " if signature[2] else ""
            return self.expr(func, scope) + "(" + injected + ", ".join(self.typed(a, scope, t) for a, (t, _o) in zip(args, signature[1])) + ")"
        if fname in FLOAT_ARGS:
            return self.expr(func, scope) + "(" + ", ".join("(float)" + self.expr(a, scope) for a in args) + ")"
        if fname in LIST_ARGS and args and strip(args[0])["k"] == "Table":
            return self.expr(func, scope) + "(" + ", ".join([self.table(strip(args[0]), scope, LIST_ARGS[fname])] + [self.expr(a, scope) for a in args[1:]]) + ")"
        if fname == "cinematicMapHelper.InList" and len(args) == 2 and strip(args[0])["k"] != "Table":
            return self.expr(func, scope) + "((System.Collections.IList)" + self.expr(args[0], scope) + ", " + self.expr(args[1], scope) + ")"
        return None

    def _untyped_call(self, func, fname, args, signature, scope):
        if func["k"] == "Index" and func.get("dot") and strip(func["obj"])["k"] == "Call" and self.returns_object(strip(func["obj"]), scope):
            return "CallMember(" + self.expr(func["obj"], scope) + ", " + cs_string(func["key"]["value"]) + "".join(", " + self.expr(a, scope) for a in args) + ")"
        if signature is None and func["k"] == "Index" and func.get("dot") and func["key"]["value"] in METHOD_ARG_TYPES and len(args) == len(METHOD_ARG_TYPES[func["key"]["value"]]):
            return self.expr(func, scope) + "(" + ", ".join(self.arg(a, scope) if t is None else self.typed(a, scope, t) for a, t in zip(args, METHOD_ARG_TYPES[func["key"]["value"]])) + ")"
        if func["k"] == "Name" and func["name"] in scope.params and scope.params[func["name"]] == "tag":
            return ident(func["name"]) + "(" + ", ".join(self.expr(a, scope) for a in args) + ")"
        return self.expr(func, scope) + "(" + ", ".join(self.arg(a, scope) for a in args) + ")"

    def signature(self, fname, count):
        """The helper overload a typed call uses: (return type, params), or None when the object has no signatures."""
        if not fname or "." not in fname:
            return None
        obj, method = fname.split(".", 1)
        if obj not in self.signatures or "." in method:
            return None
        overloads = sorted(self.signatures[obj].get(method, []), key=lambda sig: any(is_script_type(t) for t, _o in sig[1]))
        for ret, params in overloads:
            injected = any(p[0] == "Script" for p in params)
            params = [p for p in params if p[0] != "Script"]
            if sum(1 for _t, optional in params if not optional) <= count <= len(params):
                return ret, params, injected
        fewer = [(ret, [p for p in params if p[0] != "Script"], any(p[0] == "Script" for p in params)) for ret, params in overloads if len([p for p in params if p[0] != "Script"]) < count]
        return max(fewer, key=lambda sig: len(sig[1])) if fewer else None

    def typed(self, e, scope, t):
        """An argument for a parameter of C# type t: typed lambdas and lists, numbers cast, object results cast."""
        e = strip(e)
        if t.startswith("Func<") and len(split_generic(t[len("Func<"):-1])) == 1 and e["k"] == "Lambda" and not e["params"]:
            inner = t[len("Func<"):-1]
            return "() => " + (self.cond(e["body"], scope) if inner == "bool" else self.typed(e["body"], scope, inner))
        if t.startswith("Func<") and len(split_generic(t[len("Func<"):-1])) == 1 and e["k"] == "Function" and not e["params"]:
            inner = scope.child()
            inner.return_type = t[len("Func<"):-1]
            return "() =>\n{\n" + self.block(e["body"], inner, 1) + "}"
        if t.startswith("Action") and e["k"] == "Name" and e["name"] in self.hooks.functions and e["name"] not in scope.locals:
            count = len(split_generic(t[len("Action<"):-1])) if t.startswith("Action<") else 0
            names = ["arg" + str(i) for i in range(count)]
            return "(" + ", ".join(names) + ") => " + ident(e["name"]) + "(" + ", ".join(names[:len(self.hooks.functions[e["name"]]["params"])]) + ")"
        if t.startswith("Action") and e["k"] in ("Lambda", "Function"):
            count = len(split_generic(t[len("Action<"):-1])) if t.startswith("Action<") else 0
            if len(e["params"]) <= count:
                names = [ident(p) for p in e["params"]] + ["unused" + str(i) for i in range(len(e["params"]), count)]
                inner = scope.child()
                for p in e["params"]:
                    inner.params[p] = "value"
                if e["k"] == "Lambda":
                    return "(" + ", ".join(names) + ") => " + self.expr(e["body"], inner)
                return "(" + ", ".join(names) + ") =>\n{\n" + self.block(e["body"], inner, 1) + "}"
        if t.startswith("Dictionary<string, ") and e["k"] == "Table" and all(i["k"] == "Field" and i.get("named") for i in e["items"]):
            inner = t[len("Dictionary<string, "):-1]
            return "new " + t + " { " + ", ".join("[" + cs_string(i["key"]["value"]) + "] = " + self.typed(i["value"], scope, inner) for i in e["items"]) + " }"
        if t.startswith("List<") and e["k"] == "Table" and all(i["k"] == "Item" for i in e["items"]):
            inner = t[len("List<"):-1]
            return "new List<" + inner + "> { " + ", ".join(self.typed(i["value"], scope, inner) for i in e["items"]) + " }"
        if t in ("IList<object>", "List<object>") and e["k"] == "Table" and all(i["k"] == "Item" for i in e["items"]):
            return "new List<object> { " + ", ".join(self.expr(i["value"], scope) for i in e["items"]) + " }"
        if t in ("IDictionary<string, object>", "Dictionary<string, object>") and e["k"] == "Table" and not e["items"]:
            return "new Dictionary<string, object>()"
        if t == "Table" and e["k"] == "Table":
            return "LuaTable(" + self.table(e, scope) + ")"
        if t in ("float", "int", "double") and e["k"] in ("Number", "Binary", "Unary", "Call") and not self.returns_object(e, scope):
            return "(" + t + ")(" + self.expr(e, scope) + ")"
        if t not in ("object", "") and self.returns_object(e, scope):
            if t in NUMERIC_CONVERT:
                return "System.Convert." + NUMERIC_CONVERT[t] + "(" + self.expr(e, scope) + ")"
            return "(" + t + ")" + self.expr(e, scope)
        return self.arg(e, scope)

    def returns_object(self, e, scope):
        """Whether an expression is typed object in C#: a helper method returning object, GetObject/RandomItem, or a dialog's data entry."""
        if e["k"] == "Call":
            inner = self.signature(self.dotted(e["func"]), len(e["args"]))
            if inner is not None and inner[0] == "object":
                return True
            if e["func"]["k"] == "Index" and e["func"].get("dot") and e["func"]["key"]["value"] == "GetObject" and len(e["args"]) == 1 and e["args"][0]["k"] == "String" and e["args"][0]["value"] in CONTEXT_KEY_TYPES:
                return False
            return e["func"]["k"] == "Index" and e["func"].get("dot") and e["func"]["key"]["value"] in OBJECT_METHODS
        if e["k"] == "Index":
            text = self.index(e, scope)
            return any('.' + member + '["' in text for member in ("data",) + DICTIONARY_MEMBERS) and not text.startswith("((")
        if e["k"] == "Name":
            return e["name"] in scope.object_locals
        return False

    def arg(self, a, scope):
        if a["k"] == "Name" and a["name"] not in scope.params and a["name"] not in scope.locals and a["name"] not in self.hooks.statics and a["name"] not in self.hooks.dialogs and a["name"] not in KNOWN_GLOBALS and (scope.quest is None or a["name"] != scope.quest["$var"]):
            self.hooks.warnings.append("undefined Lua global " + a["name"] + " (nil in Lua) passed as null")
            return "null"
        return self.expr(a, scope)

    def binary(self, e, scope):
        op = e["op"]
        left, right = e["left"], e["right"]
        if op in ("and", "or"):
            stripped_left = left
            while stripped_left["k"] == "Paren":
                stripped_left = stripped_left["expr"]
            if op == "or" and stripped_left["k"] == "Binary" and stripped_left["op"] == "and" and not self.boolish(stripped_left["right"], scope):
                return "(" + self.cond(stripped_left["left"], scope) + " ? " + self.expr(stripped_left["right"], scope) + " : " + self.expr(right, scope) + ")"
            if self.boolish(e, scope):
                return self.expr(left, scope) + (" && " if op == "and" else " || ") + self.expr(right, scope)
            return "(" + self.cond(left, scope) + (" && " if op == "and" else " || ") + self.cond(right, scope) + ")"
        if op in ("<", ">", "<=", ">=") and (self.returns_object(strip(left), scope) or self.returns_object(strip(right), scope)):
            return "System.Convert.ToDouble(" + self.expr(left, scope) + ") " + op + " System.Convert.ToDouble(" + self.expr(right, scope) + ")"
        if op in ("==", "~=", "!="):
            cs = "==" if op == "==" else "!="
            if (strip(left)["k"] == "String") != (strip(right)["k"] == "String"):
                return ("" if cs == "==" else "!") + "Equals(" + self.expr(left, scope) + ", " + self.expr(right, scope) + ")"
            return self.expr(left, scope) + " " + cs + " " + self.expr(right, scope)
        if op == "..":
            return "(" + self.expr(left, scope) + " + \"\" + " + self.expr(right, scope) + ")"
        if op == "/":
            return "(double)(" + self.expr(left, scope) + ") / " + self.expr(right, scope)
        if op == "^":
            return "System.Math.Pow(" + self.expr(left, scope) + ", " + self.expr(right, scope) + ")"
        return self.expr(left, scope) + " " + op + " " + self.expr(right, scope)

    def table(self, e, scope, element=None, events=False):
        items = e["items"]
        if not items:
            return "new Dictionary<string, object>()" if element is None else "new List<" + element + ">()"
        if all(i["k"] == "Item" for i in items):
            if element is not None:
                return "new List<" + element + "> { " + ", ".join(self.expr(i["value"], scope) for i in items) + " }"
            if all(i["value"]["k"] == "String" for i in items):
                return "new List<string> { " + ", ".join(self.expr(i["value"], scope) for i in items) + " }"
            if all(i["value"]["k"] == "Table" and i["value"]["items"] and all(j["k"] == "Item" and j["value"]["k"] == "String" for j in i["value"]["items"]) for i in items):
                return "new List<List<string>> { " + ", ".join(self.expr(i["value"], scope) for i in items) + " }"
            return "new List<object> { " + ", ".join(self.expr(i["value"], scope) for i in items) + " }"
        parts = []
        for i in items:
            if i["k"] == "Field":
                key = cs_string(i["key"]["value"]) if i.get("named") else self.expr(i["key"], scope)
                value = strip(i["value"])
                if i.get("named") and value["k"] in ("Lambda", "Function") and (i["key"]["value"] in FIELD_DELEGATES or events):
                    delegate = FIELD_DELEGATES.get(i["key"]["value"], "Action<Unit>" if self.table_owner in ("cinematicHelper", "cinematicMapHelper") else "Action<AbilityContext>")
                    parts.append("[" + key + "] = (" + delegate + ")(" + self.expr(value, scope) + ")")
                elif i.get("named") and i["key"]["value"] == "events" and value["k"] == "Table":
                    parts.append("[" + key + "] = " + self.table(value, scope, events=True))
                else:
                    parts.append("[" + key + "] = " + self.expr(i["value"], scope))
            else:
                raise ValueError("mixed table")
        return "new Dictionary<string, object> { " + ", ".join(parts) + " }"

    # ---------- statements

    def block(self, body, scope, depth):
        for n in L.walk(body):
            if n.get("k") == "Call" and self.dotted(n["func"]) == "table.insert" and n["args"] and n["args"][0]["k"] == "Name":
                scope.lists.add(n["args"][0]["name"])
        out = []
        pad = "\t" * depth
        for name, value, shadowed in self.undeclared_assignments(body, scope):
            sig = self.signature(self.dotted(value["func"]), len(value["args"])) if value["k"] == "Call" else None
            cs_type = sig[0] if sig is not None else "object"
            cs_name = ident(name) + "Global" if shadowed else ident(name)
            scope.renames[name] = cs_name
            scope.local_types[name] = cs_type
            out.append(pad + cs_type + " " + cs_name + " = default;")
        for s in body:
            for line in self.statement(s, scope).split("\n"):
                out.append(pad + line if line else line)
        return "\n".join(out) + ("\n" if out else "")

    def undeclared_assignments(self, body, scope):
        """Names a block assigns without declaring (Lua globals used as locals), with their first assigned value, in order."""
        found = {}
        top = set(n for s in body if s["k"] == "Local" for n in s["names"])
        nested = set()
        for n in L.walk(body):
            if n.get("k") == "Local":
                nested.update(n["names"])
            if n.get("k") in ("Function", "Lambda", "NumericFor"):
                nested.update(n.get("params", [])) if n.get("k") != "NumericFor" else nested.add(n["var"])
        for n in L.walk(body):
            if n.get("k") == "Assign" and len(n["targets"]) == 1 and n["targets"][0]["k"] == "Name":
                name = n["targets"][0]["name"]
                if name not in scope.locals and name not in scope.params and name not in scope.renames and name not in top and name not in self.hooks.statics and name not in found:
                    found[name] = strip(n["values"][0])
        return [(name, value, name in nested) for name, value in found.items()]

    def statement(self, s, scope):
        k = s["k"]
        if k == "Local":
            if len(s["names"]) != 1:
                raise ValueError("multiple locals")
            name = s["names"][0]
            scope.locals.add(name)
            scope.renames.pop(name, None)
            if not s["values"]:
                return "object " + ident(name) + " = null;"
            if strip(s["values"][0])["k"] == "Number" or (strip(s["values"][0])["k"] == "Unary" and strip(s["values"][0])["operand"]["k"] == "Number"):
                return "double " + ident(name) + " = " + self.expr(s["values"][0], scope) + ";"
            if strip(s["values"][0])["k"] == "Table" and not strip(s["values"][0])["items"] and name in scope.lists:
                return "var " + ident(name) + " = new List<object>();"
            value = strip(s["values"][0])
            if self.returns_object(value, scope):
                scope.object_locals.add(name)
            if value["k"] == "Call":
                sig = self.signature(self.dotted(value["func"]), len(value["args"]))
                if sig is not None:
                    scope.local_types[name] = sig[0]
            return "var " + ident(name) + " = " + self.expr(s["values"][0], scope) + ";"
        if k == "Assign":
            if len(s["targets"]) != 1:
                raise ValueError("multiple assignment")
            target, value = strip(s["targets"][0]), strip(s["values"][0])
            if target["k"] == "Index" and target.get("dot") and target["key"]["value"] in ASSIGN_TYPES and value["k"] == "Call":
                return self.expr(target, scope) + " = (" + ASSIGN_TYPES[target["key"]["value"]] + ")" + self.expr(value, scope) + ";"
            return self.expr(target, scope) + " = " + self.expr(value, scope) + ";"
        if k == "ExprStat":
            return self.expr(s["expr"], scope) + ";"
        if k == "Return":
            if not s["values"]:
                return "return;"
            if scope.return_type:
                return "return " + self.typed(s["values"][0], scope, scope.return_type) + ";"
            return "return " + self.expr(s["values"][0], scope) + ";"
        if k == "If":
            out = []
            for i, (cond, body) in enumerate(s["clauses"]):
                out.append(("if (" if i == 0 else "else if (") + self.cond(cond, scope) + ")")
                out.append("{")
                out.append(self.block(body, scope.child(), 1).rstrip("\n"))
                out.append("}")
            if s["orelse"] is not None:
                out.append("else")
                out.append("{")
                out.append(self.block(s["orelse"], scope.child(), 1).rstrip("\n"))
                out.append("}")
            return "\n".join(o for o in out if o != "")
        if k == "NumericFor":
            inner = scope.child()
            inner.locals.add(s["var"])
            step = self.expr(s["step"], scope) if s["step"] else "1"
            return ("for (var " + ident(s["var"]) + " = " + self.expr(s["start"], scope) + "; " + ident(s["var"]) + " <= " + self.expr(s["stop"], scope) + "; " + ident(s["var"]) + " += " + step + ")\n{\n" + self.block(s["body"], inner, 1) + "}")
        if k == "Break":
            return "break;"
        if k == "Do":
            return "{\n" + self.block(s["body"], scope.child(), 1) + "}"
        raise ValueError("can't transpile statement " + k)


class HookClass:
    """The C# hooks of one quest file: methods named by purpose and number, and the file's captured locals."""

    def __init__(self, class_name):
        self.class_name = class_name
        self.methods = []
        self.statics = {}
        self.functions = {}
        self.aliases = {}
        if not hasattr(self, "signatures"):
            self.signatures = MAP_SIGNATURES
        self.dialogs = set()
        self.warnings = []
        self.counts = {}
        self.t = Transpiler(self)

    def _name(self, purpose):
        purpose = purpose[0].upper() + purpose[1:]
        self.counts[purpose] = self.counts.get(purpose, 0) + 1
        return purpose + str(self.counts[purpose])

    def _add(self, purpose, signature, body, summary):
        name = self._name(purpose)
        self.methods.append((name, signature.replace("NAME", name), body, summary))
        return self.class_name + "." + name

    def add_function(self, name, fn):
        """A Lua global function declared in the file: a private static method (its parameters object) the file's hooks call."""
        scope = Scope(self)
        for p in fn["params"]:
            scope.params[p] = "value"
        returns = any(n.get("k") == "Return" and n["values"] for n in L.walk(fn["body"]))
        self.functions[name] = fn
        body = self.t.block(fn["body"], scope, 2)
        self.methods.append((ident(name), "private static " + ("object" if returns else "void") + " " + ident(name) + "(" + ", ".join("object " + ident(p) for p in fn["params"]) + ")", body, "The file's Lua function " + name + "."))

    def event(self, fn, quest):
        """A map logic event handler: (AbilityContext context) -> void."""
        scope, sig = self._signature(fn, "void", [("context", "AbilityContext", "value")], quest)
        return self._add("Event", sig, self._body(fn, scope, "void"), "A map logic event handler.")

    def _body(self, fn, scope, return_type):
        """A method body for a Lua lambda (an expression) or function (statements)."""
        if fn["k"] == "Lambda":
            if return_type == "void":
                return "\t\t" + self.t.expr(fn["body"], scope) + ";\n"
            if return_type == "bool":
                value = self.t.cond(fn["body"], scope)
            elif return_type:
                value = self.t.typed(fn["body"], scope, return_type)
            else:
                value = self.t.expr(fn["body"], scope)
            return "\t\treturn " + value + ";\n"
        if fn["k"] == "Function":
            return self.t.block(fn["body"], scope, 2)
        return "\t\treturn " + self.t.expr(fn, scope) + ";\n"

    def _scope(self, fn, names, quest=None):
        scope = Scope(self, quest=quest)
        params = fn.get("params", []) if fn["k"] in ("Lambda", "Function") else []
        for i, p in enumerate(params):
            scope.params[p] = names[i][1] if i < len(names) else "value"
        return scope, [p for p in params] + [n for n, _ in names[len(params):]]

    def _signature(self, fn, ret, names, quest=None):
        scope, params = self._scope(fn, [(n, kind) for n, _t, kind in names], quest)
        types = [t for _n, t, _k in names]
        cs_params = ", ".join(types[i] + " " + ident(params[i]) for i in range(len(types)))
        return scope, "public static " + ret + " NAME(" + cs_params + ")"

    def status_predicate(self, field, fn):
        scope, sig = self._signature(fn, "bool", [("qs", "MapQuestStatus", "value")])
        return self._add(field, sig, self._body(fn, scope, "bool"), "The quest's " + field + ".")

    def interrupt(self, field, fn):
        scope, sig = self._signature(fn, "EmergentEventManager.PriorityAndSlots", [])
        return self._add(field, sig, self._body(fn, scope, None), "The quest's " + field + ".")

    def status_action(self, field, fn):
        scope, sig = self._signature(fn, "void", [("status", "MapQuestStatus", "value")])
        return self._add(field, sig, self._body(fn, scope, "void"), "The quest's " + field + ".")

    def results(self, name, fn):
        scope, sig = self._signature(fn, "List<Dictionary<string, object>>", [("params", "Dictionary<string, object>", "dict")])
        body = fn["body"]
        entries = []
        for item in body["items"] if body["k"] == "Table" else []:
            entries.append(self.t.expr(item["value"], scope))
        code = "\t\treturn new List<Dictionary<string, object>>\n\t\t{\n" + "".join("\t\t\t" + e + ",\n" for e in entries) + "\t\t};\n" if body["k"] == "Table" else self._body(fn, scope, None)
        return self._add("Results_" + name, sig, code, "The rewards " + name + ", as the reward parser reads them.")

    def reward_value(self, e, param):
        scope = Scope(self)
        scope.params[param] = "dict"
        sig = "public static object NAME(Dictionary<string, object> " + ident(param) + ")"
        return self._add("RewardValue", sig, "\t\treturn " + self.t.expr(e, scope) + ";\n", "A computed reward value.")

    def params(self, fn):
        scope, sig = self._signature(fn, "Dictionary<string, object>", [])
        return self._add("Params", sig, self._body(fn, scope, None), "Reward parameters.")

    def instant(self, fn, quest):
        scope, sig = self._signature(fn, "void", [("quest", "MapQuestDefinition", "value")], quest)
        scope.params.pop("quest", None)
        return self._add("Instant", sig.replace("MapQuestDefinition quest", "MapQuestDefinition definition"), self._body(fn, scope, "void"), "An instant cinematic step.")

    def step(self, e, quest):
        scope = Scope(self, quest=quest)
        sig = "public static CinematicItem NAME(MapQuestDefinition definition)"
        return self._add("Step", sig, "\t\treturn " + self.t.expr(e, scope) + ";\n", "A cinematic step.")

    def dialog_text(self, key, fn):
        scope, sig = self._signature(fn, "string", [("d", "Dialog", "value"), ("n", "DialogNode", "value")])
        return self._add(key, sig, self._body(fn, scope, None), "The node's " + key + ".")

    def dialog_condition(self, key, fn, quest):
        scope, sig = self._signature(fn, "bool", [("d", "Dialog", "value"), ("n", "DialogNode", "value")], quest)
        return self._add(key, sig, self._body(fn, scope, "bool"), "The node's " + key + ".")

    def dialog_action(self, key, fn, quest):
        scope, sig = self._signature(fn, "void", [("d", "Dialog", "value"), ("n", "DialogNode", "value")], quest)
        return self._add(key, sig, self._body(fn, scope, "void"), "The node's " + key + ".")

    def dialog_rewards(self, fn, quest):
        scope, sig = self._signature(fn, "ResultProvider", [("d", "Dialog", "value"), ("n", "DialogNode", "value")], quest)
        return self._add("Rewards", sig, self._body(fn, scope, None), "The node's rewards.")

    def dialog_params(self, fn, quest):
        scope, sig = self._signature(fn, "Dictionary<string, object>", [("d", "Dialog", "value"), ("n", "DialogNode", "value")], quest)
        return self._add("RewardsParams", sig, self._body(fn, scope, None), "The node's reward parameters.")

    def requirements(self, fn):
        scope, sig = self._signature(fn, "bool", [("t", "Func<string, bool>", "tag")])
        return self._add("Requirements", sig, self._body(fn, scope, "bool"), "Which heroes can take the dice challenge (t: whether a hero has a tag).")

    def simple(self, purpose, ret, fn, quest):
        scope, sig = self._signature(fn, ret, [], quest)
        return self._add(purpose, sig, self._body(fn, scope, None), "The node's " + purpose.lower() + ".")

    def add_static(self, name, value):
        scope = Scope(self)
        if value["k"] == "Table" and value["items"] and all(i["k"] == "Item" and i["value"]["k"] == "String" for i in value["items"]):
            cs_type = "List<string>"
        elif value["k"] == "Table":
            cs_type = "List<object>" if all(i["k"] == "Item" for i in value["items"]) else "Dictionary<string, object>"
        elif value["k"] == "String":
            cs_type = "string"
        elif value["k"] == "Number":
            cs_type = "double"
        elif value["k"] == "Bool":
            cs_type = "bool"
        else:
            cs_type = "object"
        self.statics[name] = (cs_type, self.t.expr(value, scope))

    def render(self, namespace, summary):
        lines = [
            "using System;",
            "using System.Collections.Generic;",
            "using Ironhide.Legends.Model.Content.Quests;",
            "using Ironhide.Legends.Model.Metagame;",
            "using Ironhide.Legends.Model.Metagame.Dialogs;",
            "using Ironhide.Legends.Model.Game.Units.Abilities;",
            "using Ironhide.Legends.Model.Metagame.Dialogs.Challenges;",
            "using Ironhide.Legends.Model.Metagame.Heroes;",
            "using Ironhide.Legends.Model.Metagame.Map;",
            "using Ironhide.Legends.Model.Metagame.Map.Quests;",
            "using Ironhide.Legends.Model.Metagame.Results;",
            "using static Ironhide.Legends.Model.Content.Quests.ContentApi;",
            "",
            "namespace " + namespace,
            "{",
            "\t/// <summary>" + summary + "</summary>",
            "\t[ContentHooks]",
            "\tpublic static class " + self.class_name,
            "\t{",
        ]
        for name, (cs_type, value) in self.statics.items():
            lines.append("\t\tprivate static readonly " + cs_type + " " + name + " = " + value + ";")
            lines.append("")
        for i, (name, signature, body, summary_text) in enumerate(self.methods):
            lines.append("\t\t/// <summary>" + summary_text + "</summary>")
            lines.append("\t\t" + signature)
            lines.append("\t\t{")
            lines.append(reindent(body, 3))
            lines.append("\t\t}")
            if i < len(self.methods) - 1:
                lines.append("")
        lines += ["\t}", "}", ""]
        return "\n".join(lines)
