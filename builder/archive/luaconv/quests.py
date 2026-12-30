"""Converts a Lua map-quest file into JSON (the data) plus a C# [ContentHooks] class (the behaviour JSON can't
express), for the game's JSON quest loader (Model/Content/Quests). Patterns the loader understands become JSON;
anything else becomes a C# hook transpiled from the Lua (csharp.py), which the C# compiler checks.

Raises Unsupported for statements it doesn't recognise, so a file is never half-converted.
"""
import re
import luaparse as L
import csharp as CS


class Unsupported(Exception):
    pass


LOC = {"__D": "D", "__R": "R", "__N": "N"}
STATUS_PREDICATES = {"isBlocked", "shouldRun", "autoRevealWhenClose", "canAbandonCombat", "consumesDay", "canReenter"}
INTERRUPTS = {"interruptByChance", "interruptFixed"}
LITERAL_FIELDS = {"id", "visual", "kindFlag", "revealDistance", "revealDistanceIntermediate", "maxInstancesInGame",
                  "maxInstancesInAdventure", "canHaveInterrupt", "manualVisualState", "startRevealed", "autoResolve",
                  "skipOnResolveSleep", "skipEnterCombatCinematic", "useNewMapLogic", "localizationIdOverride"}
TEXT_KEYS = {"text", "mapText", "who", "narrator", "icon", "anim"}


def is_name(e, name):
    return e["k"] == "Name" and e["name"] == name


def dotted(e):
    """'a.b.c' for an Index chain of names, else None."""
    if e["k"] == "Name":
        return e["name"]
    if e["k"] == "Index" and e.get("dot"):
        base = dotted(e["obj"])
        return base + "." + e["key"]["value"] if base else None
    return None


def call_name(e):
    """'obj.Method' for a call on a dotted name, else None."""
    if e["k"] == "Call":
        return dotted(e["func"])
    return None


def literal(e):
    """A JSON literal for a Lua literal (string, number, bool, nil, -number), else raises Unsupported."""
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
    if k == "Paren":
        return literal(e["expr"])
    raise Unsupported("not a literal: " + L.unparse(e))


def is_literal(e):
    try:
        literal(e)
        return True
    except Unsupported:
        return False


def strip_parens(e):
    while e["k"] == "Paren":
        e = e["expr"]
    return e


class QuestFile:
    def __init__(self, source, class_name):
        self.tree = L.parse(source)
        self.class_name = class_name
        self.quests = []
        self.hooks = CS.HookClass(class_name)
        self.notes = []

    # ---------- statements

    def convert(self):
        self.statements(self.tree["body"], scope={})
        return self.quests

    def statements(self, body, scope):
        for stmt in body:
            self.statement(stmt, scope)

    def statement(self, s, scope):
        k = s["k"]
        if k == "Do":
            self.statements(s["body"], dict(scope))
            return
        if k == "Local" and len(s["names"]) == 1 and len(s["values"]) == 1:
            name, value = s["names"][0], s["values"][0]
            cn = call_name(value)
            if cn == "helper.QuestDefinition":
                quest = {"$var": name, "$added": False}
                self.quests.append(quest)
                scope[name] = ("quest", quest)
                return
            if cn == "helper.CloneQuestDefinition":
                quest = {"$var": name, "$added": False, "cloneOf": literal(value["args"][0])}
                self.quests.append(quest)
                scope[name] = ("quest", quest)
                return
            if cn == "dialogs.CreateDialog":
                quest = self.current_quest(scope)
                if len(value["args"]) != 2:
                    raise Unsupported("CreateDialog with a start action")
                dialog = {"id": literal(value["args"][0]), "nodes": [self.dialog_node(n["value"], quest) for n in value["args"][1]["items"]]}
                quest.setdefault("dialogs", {})[name] = dialog
                scope[name] = ("dialog", name)
                self.hooks.dialogs.add(name)
                return
            quest = self.current_quest(scope, required=False)
            self.hooks.add_static(name, value)
            scope[name] = ("static", name)
            return
        if k == "FunctionDecl" and not s["method"] and len(s["name"]) == 1:
            self.hooks.add_function(s["name"][0], s["func"])
            scope[s["name"][0]] = ("function", s["name"][0])
            return
        if k == "Assign" and len(s["targets"]) == 1:
            target = s["targets"][0]
            if target["k"] == "Index" and target.get("dot") and target["obj"]["k"] == "Name" and scope.get(target["obj"]["name"], (None,))[0] == "quest":
                quest = scope[target["obj"]["name"]][1]
                self.quest_field(quest, target["key"]["value"], s["values"][0], scope)
                return
            raise Unsupported("line %d: assignment %s" % (s["line"], L.unparse(target)))
        if k == "ExprStat":
            e = s["expr"]
            cn = call_name(e)
            if cn == "helper.AddQuest":
                var = e["args"][0]
                if var["k"] == "Name" and scope.get(var["name"], (None,))[0] == "quest":
                    scope[var["name"]][1]["$added"] = True
                    return
            if e["k"] == "Call" and e["func"]["k"] == "Index" and e["func"]["obj"]["k"] == "Name" and scope.get(e["func"]["obj"]["name"], (None,))[0] == "quest":
                quest = scope[e["func"]["obj"]["name"]][1]
                method = e["func"]["key"]["value"]
                if method == "AddCinematic":
                    name = literal(e["args"][0])
                    quest.setdefault("cinematics", {})[name] = self.cinematic(e["args"][1], quest, scope)
                    return
                if method == "AddEvent" and len(e["args"]) == 2 and e["args"][0]["k"] == "String":
                    handler = strip_parens(e["args"][1])
                    if call_name(handler) != "logicHelper.Handler" or len(handler["args"]) != 2:
                        raise Unsupported("line %d: AddEvent without logicHelper.Handler(priority, function)" % s["line"])
                    priority = strip_parens(handler["args"][0])
                    path = dotted(priority)
                    if is_literal(priority):
                        priority = literal(priority)
                    elif path and path.startswith("custom."):
                        priority = {"custom": path[len("custom."):]}
                    else:
                        raise Unsupported("line %d: event priority %s" % (s["line"], L.unparse(priority)))
                    fn = strip_parens(handler["args"][1])
                    if fn["k"] not in ("Function", "Lambda") or len(fn["params"]) > 1:
                        raise Unsupported("line %d: event handler is not a function of the context" % s["line"])
                    quest.setdefault("events", {})[e["args"][0]["value"]] = {"priority": priority, "hook": self.hooks.event(fn, quest)}
                    return
                raise Unsupported("line %d: quest.%s" % (s["line"], method))
            if cn == "print":
                return
        raise Unsupported("line %d: statement %s" % (s["line"], s["k"]))

    def current_quest(self, scope, required=True):
        for kind, value in reversed(list(scope.values())):
            if kind == "quest":
                return value
        if required:
            raise Unsupported("a dialog or local outside a quest")
        return None

    # ---------- quest fields

    def quest_field(self, quest, field, v, scope):
        qid = lambda: quest.get("id", quest["$var"])
        if field in LITERAL_FIELDS:
            quest[field] = literal(v)
        elif field in ("encounters", "tags"):
            if v["k"] != "Table" or not all(i["k"] == "Item" for i in v["items"]):
                raise Unsupported(field + " is not a list")
            quest[field] = [literal(i["value"]) for i in v["items"]]
        elif field in STATUS_PREDICATES:
            if v["k"] == "Lambda" and v["body"]["k"] == "Bool":
                quest[field] = v["body"]["value"]
            else:
                quest[field] = {"hook": self.hooks.status_predicate(field, v)}
        elif field in INTERRUPTS:
            body = v["body"] if v["k"] == "Lambda" else None
            if body is not None and call_name(body) == "helper.PriorityAndSlots" and all(is_literal(a) for a in body["args"]):
                quest[field] = {"priority": literal(body["args"][0]), "slots": literal(body["args"][1])}
            else:
                quest[field] = {"hook": self.hooks.interrupt(field, v)}
        elif field in ("init", "added"):
            quest[field] = {"hook": self.hooks.status_action(field, v)}
        elif field == "results":
            if v["k"] != "Table":
                raise Unsupported("results is not a table")
            results = {}
            for item in v["items"]:
                if item["k"] != "Field" or not item.get("named"):
                    raise Unsupported("results entry without a name")
                results[item["key"]["value"]] = self.result(item["value"], item["key"]["value"])
            quest["results"] = results
        else:
            raise Unsupported("quest field " + field)

    # ---------- results

    def result(self, e, name):
        if call_name(e) != "cinematicMapHelper.Result" or e["args"][0]["k"] != "Lambda":
            raise Unsupported("result %s is not cinematicMapHelper.Result(|params| {...})" % name)
        lam = e["args"][0]
        param = lam["params"][0] if lam["params"] else "params"
        body = lam["body"]
        try:
            if body["k"] != "Table":
                raise Unsupported("not a list")
            return [self.reward(item["value"], param) for item in body["items"] if self._is_item(item)]
        except Unsupported as reason:
            self.notes.append("result %s -> hook (%s)" % (name, reason))
            return {"hook": self.hooks.results(name, lam)}

    @staticmethod
    def _is_item(item):
        if item["k"] != "Item":
            raise Unsupported("a reward list with named entries")
        return True

    def reward(self, e, param):
        if e["k"] != "Table":
            raise Unsupported("a reward that isn't a table")
        out = {}
        for f in e["items"]:
            if f["k"] != "Field" or not f.get("named"):
                raise Unsupported("a reward field without a name")
            out[f["key"]["value"]] = self.reward_value(f["value"], param)
        return out

    def reward_value(self, e, param, hooks=True):
        try:
            return self._reward_value(e, param)
        except Unsupported:
            if not hooks:
                raise
            return {"hook": self.hooks.reward_value(e, param)}

    def _reward_value(self, e, param):
        e = strip_parens(e)
        if is_literal(e):
            return literal(e)
        d = dotted(e)
        if d and d.startswith(param + "."):
            return {"param": d[len(param) + 1:]}
        cfg = self.config_path(e)
        if cfg:
            return {"config": cfg}
        if e["k"] == "Binary" and e["op"] in ("*", "/") and self.config_path(strip_parens(e["left"])) and strip_parens(e["right"])["k"] == "Number":
            factor = strip_parens(e["right"])["value"]
            return {"config": self.config_path(strip_parens(e["left"])), "scale": factor if e["op"] == "*" else 1.0 / factor}
        if e["k"] == "Lambda" and not e["params"]:
            return {"lazy": self._reward_value(e["body"], param)}
        if e["k"] == "Unary" and e["op"] == "-":
            return {"negate": self._reward_value(e["operand"], param)}
        cn = call_name(e)
        if cn == "cinematicMapHelper.Party" and not e["args"]:
            return {"party": True}
        if cn == "cinematicMapHelper.PartyRandom" and len(e["args"]) == 1 and e["args"][0]["k"] == "Number":
            return {"randomHeroes": e["args"][0]["value"]}
        if cn == "cinematicMapHelper.HeroByTag" and len(e["args"]) == 1 and e["args"][0]["k"] == "String":
            return {"heroByTag": e["args"][0]["value"]}
        if cn == "cinematicMapHelper.StoreContentFromLootTable" and len(e["args"]) == 1 and e["args"][0]["k"] == "Table":
            return {"lootFromTable": [self.reward(i["value"], param) for i in e["args"][0]["items"] if self._is_item(i)]}
        if e["k"] == "Table" and all(i["k"] == "Item" for i in e["items"]):
            return [self._reward_value(i["value"], param) for i in e["items"]]
        chain = self.choose(e, param)
        if chain:
            return chain
        raise Unsupported("reward value " + L.unparse(e))

    def choose(self, e, param):
        """a and X or (b and Y or Z) -> {"choose": [{"when": a, "then": X}, ...], "else": Z} (a, b: reward values judged by Lua truthiness)."""
        branches = []
        while True:
            e = strip_parens(e)
            left = strip_parens(e["left"]) if e["k"] == "Binary" else None
            if e["k"] == "Binary" and e["op"] == "or" and left["k"] == "Binary" and left["op"] == "and" and not self._falsy_possible(left["right"]):
                try:
                    when = self.reward_value(left["left"], param, hooks=False)
                    then = self.reward_value(left["right"], param, hooks=False)
                except Unsupported:
                    return None
                branches.append({"when": when, "then": then})
                e = e["right"]
                continue
            break
        if not branches:
            return None
        try:
            return {"choose": branches, "else": self.reward_value(e, param, hooks=False)}
        except Unsupported:
            return None

    @staticmethod
    def _falsy_possible(e):
        """Whether Lua's a and b or c could pick c although a is true (b false or nil): only when b isn't a number, string, table or config value."""
        e = strip_parens(e)
        return e["k"] in ("Bool", "Nil")

    @staticmethod
    def config_path(e):
        """'a.b' for config.a.b() or config.a.b, else None."""
        target = e["func"] if e["k"] == "Call" and not e["args"] else e
        d = dotted(target)
        if d and d.startswith("config."):
            return d[len("config."):]
        return None

    # ---------- cinematics

    def cinematic(self, e, quest, scope):
        if call_name(e) != "cinematicMapHelper.Cinematic" or e["args"][0]["k"] != "Table":
            raise Unsupported("a cinematic that isn't cinematicMapHelper.Cinematic({...})")
        return [self.step(i["value"], quest, scope) for i in e["args"][0]["items"] if self._is_item(i)]

    def step(self, e, quest, scope):
        cn = call_name(e)
        if cn == "cinematicMapHelper.ShowRewards" and len(e["args"]) == 3 and e["args"][0]["k"] == "String":
            results = self.quest_results_ref(e["args"][1])
            if results is not None:
                step = {"title": e["args"][0]["value"], "results": results}
                params = self.params(e["args"][2], None)
                if params is None:
                    params = {"hook": self.hooks.params(e["args"][2])}
                if params:
                    step["params"] = params
                return {"showRewards": step}
        if cn == "cinematicMapHelper.ShowDialogInstance" and len(e["args"]) == 1 and e["args"][0]["k"] == "Name":
            name = e["args"][0]["name"]
            if scope.get(name, (None,))[0] == "dialog":
                return {"showDialog": name}
        if cn == "cinematicMapHelper.Instant" and e["args"][0]["k"] == "Function" and len(e["args"][0]["body"]) == 1:
            s = e["args"][0]["body"][0]
            if s["k"] == "ExprStat" and L.unparse(s["expr"]["func"]) == "cinematicMapHelper.CurrentNode().SetVisualState" and len(s["expr"]["args"]) == 1 and s["expr"]["args"][0]["k"] == "String":
                return {"setNodeVisualState": s["expr"]["args"][0]["value"]}
            if s["k"] == "Assign" and L.unparse(s["targets"][0]) == "cinematicMapHelper.CurrentQuestStatus().encounters":
                v = s["values"][0]
                if v["k"] == "Table" and all(i["k"] == "Item" and i["value"]["k"] == "String" for i in v["items"]):
                    return {"setEncounters": [i["value"]["value"] for i in v["items"]]}
                if dotted(v) == quest["$var"] + ".encounters":
                    return {"setEncounters": "quest"}
        if cn == "cinematicMapHelper.Instant" and e["args"][0]["k"] == "Function":
            actions = self.actions(e["args"][0])
            if actions is not None and actions:
                return {"do": actions}
            return {"instant": self.hooks.instant(e["args"][0], quest)}
        if cn and cn.startswith("cinematicMapHelper.") and all(is_literal(a) for a in e["args"]):
            return {"helper": cn.split(".", 1)[1], "args": [literal(a) for a in e["args"]]}
        return {"hook": self.hooks.step(e, quest)}

    @staticmethod
    def quest_results_ref(e):
        """'x' for || quest.results.x (any quest variable), else None."""
        if e["k"] == "Lambda" and not e["params"]:
            d = dotted(e["body"])
            if d and d.count(".") == 2 and d.split(".")[1] == "results":
                return d.split(".")[2]
        return None

    def params(self, e, dialog_param):
        """Reward parameters as JSON, or None when they need a hook."""
        if e["k"] != "Lambda" or strip_parens(e["body"])["k"] != "Table":
            return None
        out = {}
        for f in strip_parens(e["body"])["items"]:
            if f["k"] != "Field" or not f.get("named"):
                return None
            v = strip_parens(f["value"])
            key = f["key"]["value"]
            d = dotted(v)
            if e["params"] and d and d.startswith(e["params"][0] + ".data.") and d.count(".") == 2:
                out[key] = {"data": d.split(".")[2]}
            elif L.unparse(v).startswith("cinematicMapHelper.CurrentNode().tags.Contains(") and v["args"][0]["k"] == "String":
                out[key] = {"nodeTag": v["args"][0]["value"]}
            elif v["k"] == "Binary" and v["op"] == ">=" and L.unparse(v["left"]) == "cinematicMapHelper.PartyStars()" and self.config_path(v["right"]):
                out[key] = {"partyStarsAtLeast": {"config": self.config_path(v["right"])}}
            elif is_literal(v):
                out[key] = literal(v)
            else:
                return None
        return out

    # ---------- actions

    CONTEXTS = {"cinematicMapHelper.Guild().context": "guild", "cinematicMapHelper.CurrentQuestStatus().context": "quest"}

    def actions(self, fn):
        """A function body made only of context counter updates, dice-hero memory and prints, as an action list; else None."""
        if fn["k"] != "Function":
            return None
        d = fn["params"][0] if fn["params"] else None
        n = fn["params"][1] if len(fn["params"]) > 1 else None
        out = []
        for st in fn["body"]:
            if st["k"] == "ExprStat" and call_name(st["expr"]) == "print":
                continue
            if st["k"] == "ExprStat" and st["expr"]["k"] == "Call" and st["expr"]["func"]["k"] == "Index":
                call = st["expr"]
                obj = L.unparse(call["func"]["obj"])
                method = call["func"]["key"]["value"]
                target = self.CONTEXTS.get(obj)
                if target and method == "SetInt" and len(call["args"]) == 2 and call["args"][0]["k"] == "String":
                    key = call["args"][0]["value"]
                    value = strip_parens(call["args"][1])
                    get = obj + ".GetInt"
                    if value["k"] == "Number":
                        out.append({target + "Int": key, "set": value["value"]})
                        continue
                    if value["k"] == "Call" and L.unparse(value["func"]) == get and value["args"][0]["k"] == "String":
                        out.append({target + "Int": key, "copyFrom": value["args"][0]["value"]} if value["args"][0]["value"] != key else {target + "Int": key, "add": 0})
                        continue
                    if value["k"] == "Binary" and value["op"] in ("+", "-") and value["right"]["k"] == "Number":
                        left = strip_parens(value["left"])
                        if left["k"] == "Call" and L.unparse(left["func"]) == get and left["args"][0]["k"] == "String" and left["args"][0]["value"] == key:
                            out.append({target + "Int": key, "add": value["right"]["value"] if value["op"] == "+" else -value["right"]["value"]})
                            continue
                if target and method == "SetObject" and len(call["args"]) == 2 and call["args"][0]["k"] == "String" and is_literal(call["args"][1]):
                    out.append({target + "Object": call["args"][0]["value"], "set": literal(call["args"][1])})
                    continue
            if st["k"] == "Assign" and d and len(st["targets"]) == 1:
                lhs, rhs = L.unparse(st["targets"][0]), L.unparse(st["values"][0])
                if lhs == d + ".data.hero" and rhs == d + ".challenge.heroesSuccess[0]":
                    out.append({"rememberChallengeHero": "success"})
                    continue
                if lhs == d + ".data.hero" and rhs == d + ".challenge.heroesFailure[0]":
                    out.append({"rememberChallengeHero": "failure"})
                    continue
                if n and re.fullmatch(re.escape(d) + r"\.data\.(\w+)", lhs) and rhs == n + ".data." + lhs.split(".")[-1]:
                    out.append({"copyNodeData": lhs.split(".")[-1]})
                    continue
            return None
        return out

    # ---------- dialogs

    def dialog_node(self, e, quest):
        if e["k"] != "Table":
            raise Unsupported("a dialog node that isn't a table")
        node = {}
        for f in e["items"]:
            if f["k"] != "Field" or not f.get("named"):
                raise Unsupported("a dialog node entry without a name")
            key, v = f["key"]["value"], f["value"]
            node[key] = self.dialog_value(key, v, quest)
        return node

    def dialog_value(self, key, v, quest):
        if key == "type":
            d = dotted(v)
            if not d or not d.startswith("DialogType."):
                raise Unsupported("dialog type " + L.unparse(v))
            return d.split(".")[1]
        if key in ("subtype", "id", "jumpTo", "exit", "inheritFrom"):
            return literal(v)
        if key == "children":
            return [self.dialog_node(i["value"], quest) for i in v["items"] if self._is_item(i)]
        if key in TEXT_KEYS:
            text = self.text(v)
            return text if text is not None else {"hook": self.hooks.dialog_text(key, v)}
        if key in ("condition", "enabled"):
            if v["k"] == "Lambda":
                body = strip_parens(v["body"])
                if body["k"] == "Bool":
                    return body["value"]
                if v["params"] and body["k"] == "Binary" and body["op"] == "==" and L.unparse(body["left"]) == v["params"][0] + ".challenge.result" and body["right"]["k"] == "String":
                    return {"challenge": body["right"]["value"]}
            return {"hook": self.hooks.dialog_condition(key, v, quest)}
        if key in ("onEnter", "onChoose", "onAfter"):
            actions = self.actions(v)
            if actions is not None:
                return actions[0] if len(actions) == 1 and "rememberChallengeHero" in actions[0] else {"do": actions}
            if v["k"] == "Function" and len(v["body"]) == 1 and v["params"]:
                s = v["body"][0]
                d = v["params"][0]
                if s["k"] == "Assign" and L.unparse(s["targets"][0]) == d + ".data.hero":
                    rhs = L.unparse(s["values"][0])
                    if rhs == d + ".challenge.heroesSuccess[0]":
                        return {"rememberChallengeHero": "success"}
                    if rhs == d + ".challenge.heroesFailure[0]":
                        return {"rememberChallengeHero": "failure"}
            return {"hook": self.hooks.dialog_action(key, v, quest)}
        if key == "rewards":
            ref = self.quest_results_ref(v)
            if ref is not None:
                return {"results": ref}
            return {"hook": self.hooks.dialog_rewards(v, quest)}
        if key == "rewardsParams":
            params = self.params(v, None)
            return params if params is not None else {"hook": self.hooks.dialog_params(v, quest)}
        if key == "challenge":
            out = {}
            for f in v["items"]:
                if f["k"] == "Field" and f["key"].get("value") == "requirements":
                    out["requirements"] = self.requirements(f["value"])
                else:
                    raise Unsupported("challenge entry " + L.unparse(f.get("value", f)))
            return out
        if key == "item":
            if v["k"] == "Lambda" and v["body"]["k"] == "String":
                return v["body"]["value"]
            return {"hook": self.hooks.simple("Item", "string", v, quest)}
        if key == "amount":
            if v["k"] == "Lambda" and v["body"]["k"] == "Number":
                return v["body"]["value"]
            return {"hook": self.hooks.simple("Amount", "int", v, quest)}
        raise Unsupported("dialog node field " + key)

    @staticmethod
    def text(v):
        """A dialog text as JSON (a string or a localized text), or None when it needs a hook."""
        if v["k"] != "Lambda":
            return None
        body = strip_parens(v["body"])
        if body["k"] == "String":
            return body["value"]
        if body["k"] == "Call" and body["func"]["k"] == "Name" and body["func"]["name"] in LOC and len(body["args"]) == 2 and body["args"][0]["k"] == "Number" and body["args"][1]["k"] == "String":
            return {"loc": LOC[body["func"]["name"]], "id": body["args"][0]["value"], "en": body["args"][1]["value"]}
        return None

    def requirements(self, v):
        if v["k"] != "Lambda" or len(v["params"]) != 1:
            return {"hook": self.hooks.requirements(v)}
        t = v["params"][0]
        body = strip_parens(v["body"])
        if body["k"] == "Bool":
            return body["value"]

        def tags(e, op):
            e = strip_parens(e)
            if e["k"] == "Call" and is_name(e["func"], t) and len(e["args"]) == 1 and e["args"][0]["k"] == "String":
                return [e["args"][0]["value"]]
            if e["k"] == "Binary" and e["op"] == op:
                left, right = tags(e["left"], op), tags(e["right"], op)
                return left + right if left is not None and right is not None else None
            return None
        single = tags(body, None)
        if single:
            return single[0]
        for op, key in (("or", "any"), ("and", "all")):
            found = tags(body, op)
            if found:
                return {key: found}
        return {"hook": self.hooks.requirements(v)}

    # ---------- output

    def json_quests(self):
        out = []
        for quest in self.quests:
            if not quest["$added"]:
                self.notes.append("quest %s is never added (helper.AddQuest), skipped" % quest.get("id"))
                continue
            ordered = {}
            for key in ("cloneOf", "id"):
                if key in quest:
                    ordered[key] = quest[key]
            for key, value in quest.items():
                if key.startswith("$") or key in ordered or key in ("dialogs", "cinematics"):
                    continue
                ordered[key] = value
            if "dialogs" in quest:
                ordered["dialogs"] = quest["dialogs"]
            if "cinematics" in quest:
                ordered["cinematics"] = quest["cinematics"]
            out.append(ordered)
        return out
