"""Parser for the Lua the game's content is written in: Lua 5.2 as MoonSharp runs it, plus MoonSharp's
short lambdas (`|a, b| expr` and `|| expr`) and `!=` (an alias of `~=`). Produces plain-dict syntax trees for the Lua-to-JSON/C#
converter and the content inventory.

Every node is a dict with "k" (kind) and "line"; see the parse_* methods for the fields of each kind.
"""
import re

KEYWORDS = {"and", "break", "do", "else", "elseif", "end", "false", "for", "function", "goto", "if", "in",
            "local", "nil", "not", "or", "repeat", "return", "then", "true", "until", "while"}

TOKEN_RE = re.compile(r"""
    (?P<ws>[ \t\r\n]+)
  | (?P<longcomment>--\[(?P<lceq>=*)\[.*?\](?P=lceq)\])
  | (?P<comment>--[^\n]*)
  | (?P<longstring>\[(?P<lseq>=*)\[.*?\](?P=lseq)\])
  | (?P<string>"(?:[^"\\\n]|\\.)*"|'(?:[^'\\\n]|\\.)*')
  | (?P<number>0[xX][0-9a-fA-F]+|(?:\d+\.?\d*|\.\d+)(?:[eE][+-]?\d+)?)
  | (?P<name>[A-Za-z_][A-Za-z0-9_]*)
  | (?P<op>\.\.\.|\.\.|==|~=|!=|<=|>=|::|\|\||[-+*/%^\#<>=(){}\[\];:,.|])
""", re.S | re.X)

ESCAPES = {"n": "\n", "t": "\t", "r": "\r", "a": "\a", "b": "\b", "f": "\f", "v": "\v", "\\": "\\", '"': '"',
           "'": "'", "\n": "\n"}


class LuaSyntaxError(Exception):
    pass


def unescape(body):
    out, i = [], 0
    while i < len(body):
        c = body[i]
        if c == "\\" and i + 1 < len(body):
            n = body[i + 1]
            if n in ESCAPES:
                out.append(ESCAPES[n]); i += 2; continue
            if n.isdigit():
                m = re.match(r"\d{1,3}", body[i + 1:])
                out.append(chr(int(m.group(0)))); i += 1 + len(m.group(0)); continue
            if n == "x":
                out.append(chr(int(body[i + 2:i + 4], 16))); i += 4; continue
            if n == "z":
                i += 2
                while i < len(body) and body[i] in " \t\r\n":
                    i += 1
                continue
            out.append(n); i += 2; continue
        out.append(c); i += 1
    return "".join(out)


def tokenize(src):
    tokens, pos, line = [], 0, 1
    if src.startswith("﻿"):
        pos = 1
    while pos < len(src):
        m = TOKEN_RE.match(src, pos)
        if not m:
            raise LuaSyntaxError("line %d: unexpected character %r" % (line, src[pos]))
        kind = m.lastgroup
        text = m.group(0)
        if kind in ("longstring",):
            eq = m.group("lseq")
            body = text[2 + len(eq):-2 - len(eq)]
            if body.startswith("\n"):
                body = body[1:]
            tokens.append(("string", body, line))
        elif kind == "string":
            tokens.append(("string", unescape(text[1:-1]), line))
        elif kind == "number":
            tokens.append(("number", text, line))
        elif kind == "name":
            tokens.append(("kw" if text in KEYWORDS else "name", text, line))
        elif kind == "op":
            tokens.append(("op", text, line))
        line += text.count("\n")
        pos = m.end()
    tokens.append(("eof", None, line))
    return tokens


BINARY = {
    "or": 1, "and": 2,
    "<": 3, ">": 3, "<=": 3, ">=": 3, "~=": 3, "!=": 3, "==": 3,
    "..": 5,
    "+": 6, "-": 6,
    "*": 7, "/": 7, "%": 7,
    "^": 10,
}
RIGHT_ASSOC = {"..", "^"}
UNARY_PRIORITY = 8


class Parser:
    def __init__(self, src):
        self.t = tokenize(src)
        self.i = 0

    def peek(self, offset=0):
        return self.t[self.i + offset]

    def next(self):
        tok = self.t[self.i]
        self.i += 1
        return tok

    def check(self, kind, value=None):
        tok = self.t[self.i]
        return tok[0] == kind and (value is None or tok[1] == value)

    def accept(self, kind, value=None):
        if self.check(kind, value):
            return self.next()
        return None

    def expect(self, kind, value=None):
        tok = self.next()
        if tok[0] != kind or (value is not None and tok[1] != value):
            raise LuaSyntaxError("line %d: expected %s, found %r" % (tok[2], value or kind, tok[1]))
        return tok

    def line(self):
        return self.t[self.i][2]

    # ---- blocks and statements

    def parse_chunk(self):
        body = self.parse_block()
        if not self.check("eof"):
            tok = self.peek()
            raise LuaSyntaxError("line %d: unexpected %r" % (tok[2], tok[1]))
        return {"k": "Chunk", "body": body, "line": 1}

    def block_ends(self):
        tok = self.peek()
        return tok[0] == "eof" or (tok[0] == "kw" and tok[1] in ("end", "else", "elseif", "until"))

    def parse_block(self):
        stmts = []
        while not self.block_ends():
            if self.check("kw", "return"):
                line = self.next()[2]
                values = [] if (self.block_ends() or self.check("op", ";")) else self.parse_exprlist()
                self.accept("op", ";")
                stmts.append({"k": "Return", "values": values, "line": line})
                break
            stmt = self.parse_statement()
            if stmt is not None:
                stmts.append(stmt)
        return stmts

    def parse_statement(self):
        line = self.line()
        if self.accept("op", ";"):
            return None
        if self.accept("kw", "do"):
            body = self.parse_block()
            self.expect("kw", "end")
            return {"k": "Do", "body": body, "line": line}
        if self.accept("kw", "while"):
            cond = self.parse_expr()
            self.expect("kw", "do")
            body = self.parse_block()
            self.expect("kw", "end")
            return {"k": "While", "cond": cond, "body": body, "line": line}
        if self.accept("kw", "repeat"):
            body = self.parse_block()
            self.expect("kw", "until")
            return {"k": "Repeat", "body": body, "cond": self.parse_expr(), "line": line}
        if self.accept("kw", "if"):
            clauses = []
            cond = self.parse_expr()
            self.expect("kw", "then")
            clauses.append((cond, self.parse_block()))
            orelse = None
            while True:
                if self.accept("kw", "elseif"):
                    cond = self.parse_expr()
                    self.expect("kw", "then")
                    clauses.append((cond, self.parse_block()))
                elif self.accept("kw", "else"):
                    orelse = self.parse_block()
                    self.expect("kw", "end")
                    break
                else:
                    self.expect("kw", "end")
                    break
            return {"k": "If", "clauses": clauses, "orelse": orelse, "line": line}
        if self.accept("kw", "for"):
            first = self.expect("name")[1]
            if self.accept("op", "="):
                start = self.parse_expr()
                self.expect("op", ",")
                stop = self.parse_expr()
                step = self.parse_expr() if self.accept("op", ",") else None
                self.expect("kw", "do")
                body = self.parse_block()
                self.expect("kw", "end")
                return {"k": "NumericFor", "var": first, "start": start, "stop": stop, "step": step, "body": body,
                        "line": line}
            names = [first]
            while self.accept("op", ","):
                names.append(self.expect("name")[1])
            self.expect("kw", "in")
            exprs = self.parse_exprlist()
            self.expect("kw", "do")
            body = self.parse_block()
            self.expect("kw", "end")
            return {"k": "GenericFor", "names": names, "exprs": exprs, "body": body, "line": line}
        if self.accept("kw", "function"):
            name = [self.expect("name")[1]]
            method = False
            while self.check("op", ".") or self.check("op", ":"):
                sep = self.next()[1]
                name.append(self.expect("name")[1])
                if sep == ":":
                    method = True
                    break
            func = self.parse_funcbody(line)
            return {"k": "FunctionDecl", "name": name, "method": method, "func": func, "line": line}
        if self.accept("kw", "local"):
            if self.accept("kw", "function"):
                name = self.expect("name")[1]
                return {"k": "LocalFunction", "name": name, "func": self.parse_funcbody(line), "line": line}
            names = [self.expect("name")[1]]
            while self.accept("op", ","):
                names.append(self.expect("name")[1])
            values = self.parse_exprlist() if self.accept("op", "=") else []
            return {"k": "Local", "names": names, "values": values, "line": line}
        if self.accept("kw", "break"):
            return {"k": "Break", "line": line}
        if self.accept("kw", "goto"):
            return {"k": "Goto", "label": self.expect("name")[1], "line": line}
        if self.accept("op", "::"):
            label = self.expect("name")[1]
            self.expect("op", "::")
            return {"k": "Label", "label": label, "line": line}
        expr = self.parse_suffixed()
        if self.check("op", "=") or self.check("op", ","):
            targets = [expr]
            while self.accept("op", ","):
                targets.append(self.parse_suffixed())
            self.expect("op", "=")
            return {"k": "Assign", "targets": targets, "values": self.parse_exprlist(), "line": line}
        if expr["k"] not in ("Call", "MethodCall"):
            raise LuaSyntaxError("line %d: syntax error near %r" % (line, self.peek()[1]))
        return {"k": "ExprStat", "expr": expr, "line": line}

    def parse_funcbody(self, line):
        self.expect("op", "(")
        params, vararg = [], False
        if not self.check("op", ")"):
            while True:
                if self.accept("op", "..."):
                    vararg = True
                    break
                params.append(self.expect("name")[1])
                if not self.accept("op", ","):
                    break
        self.expect("op", ")")
        body = self.parse_block()
        self.expect("kw", "end")
        return {"k": "Function", "params": params, "vararg": vararg, "body": body, "line": line}

    # ---- expressions

    def parse_exprlist(self):
        exprs = [self.parse_expr()]
        while self.accept("op", ","):
            exprs.append(self.parse_expr())
        return exprs

    def parse_expr(self, limit=0):
        line = self.line()
        tok = self.peek()
        if (tok[0] == "kw" and tok[1] == "not") or (tok[0] == "op" and tok[1] in ("-", "#")):
            self.next()
            left = {"k": "Unary", "op": tok[1], "operand": self.parse_expr(UNARY_PRIORITY), "line": line}
        else:
            left = self.parse_simple()
        while True:
            tok = self.peek()
            op = tok[1] if tok[0] in ("op", "kw") else None
            prio = BINARY.get(op)
            if prio is None or prio <= limit:
                break
            self.next()
            right = self.parse_expr(prio - 1 if op in RIGHT_ASSOC else prio)
            left = {"k": "Binary", "op": op, "left": left, "right": right, "line": tok[2]}
        return left

    def parse_simple(self):
        tok = self.peek()
        line = tok[2]
        if tok[0] == "number":
            self.next()
            text = tok[1]
            value = int(text, 16) if text.lower().startswith("0x") else (float(text) if re.search(r"[.eE]", text) else int(text))
            return {"k": "Number", "value": value, "text": text, "line": line}
        if tok[0] == "string":
            self.next()
            return {"k": "String", "value": tok[1], "line": line}
        if tok[0] == "kw" and tok[1] == "nil":
            self.next()
            return {"k": "Nil", "line": line}
        if tok[0] == "kw" and tok[1] in ("true", "false"):
            self.next()
            return {"k": "Bool", "value": tok[1] == "true", "line": line}
        if tok[0] == "op" and tok[1] == "...":
            self.next()
            return {"k": "Vararg", "line": line}
        if tok[0] == "op" and tok[1] == "{":
            return self.parse_table()
        if tok[0] == "kw" and tok[1] == "function":
            self.next()
            return self.parse_funcbody(line)
        if tok[0] == "op" and tok[1] in ("|", "||"):
            return self.parse_short_lambda()
        return self.parse_suffixed()

    def parse_short_lambda(self):
        line = self.line()
        params = []
        if not self.accept("op", "||"):
            self.expect("op", "|")
            if not self.check("op", "|"):
                params.append(self.expect("name")[1])
                while self.accept("op", ","):
                    params.append(self.expect("name")[1])
            self.expect("op", "|")
        body = self.parse_expr()
        return {"k": "Lambda", "params": params, "body": body, "line": line}

    def parse_primary(self):
        tok = self.next()
        if tok[0] == "name":
            return {"k": "Name", "name": tok[1], "line": tok[2]}
        if tok[0] == "op" and tok[1] == "(":
            expr = self.parse_expr()
            self.expect("op", ")")
            return {"k": "Paren", "expr": expr, "line": tok[2]}
        raise LuaSyntaxError("line %d: unexpected %r" % (tok[2], tok[1]))

    def parse_suffixed(self):
        expr = self.parse_primary()
        while True:
            line = self.line()
            if self.accept("op", "."):
                expr = {"k": "Index", "obj": expr, "key": {"k": "String", "value": self.expect("name")[1], "line": line},
                        "dot": True, "line": line}
            elif self.accept("op", "["):
                key = self.parse_expr()
                self.expect("op", "]")
                expr = {"k": "Index", "obj": expr, "key": key, "dot": False, "line": line}
            elif self.accept("op", ":"):
                name = self.expect("name")[1]
                expr = {"k": "MethodCall", "obj": expr, "name": name, "args": self.parse_args(), "line": line}
            elif self.check("op", "(") or self.check("op", "{") or self.check("string"):
                expr = {"k": "Call", "func": expr, "args": self.parse_args(), "line": line}
            else:
                return expr

    def parse_args(self):
        if self.check("string"):
            tok = self.next()
            return [{"k": "String", "value": tok[1], "line": tok[2]}]
        if self.check("op", "{"):
            return [self.parse_table()]
        self.expect("op", "(")
        args = [] if self.check("op", ")") else self.parse_exprlist()
        self.expect("op", ")")
        return args

    def parse_table(self):
        line = self.expect("op", "{")[2]
        items = []
        while not self.check("op", "}"):
            iline = self.line()
            if self.check("op", "["):
                self.next()
                key = self.parse_expr()
                self.expect("op", "]")
                self.expect("op", "=")
                items.append({"k": "Field", "key": key, "value": self.parse_expr(), "line": iline})
            elif self.check("name") and self.peek(1)[0] == "op" and self.peek(1)[1] == "=":
                name = self.next()[1]
                self.next()
                items.append({"k": "Field", "key": {"k": "String", "value": name, "line": iline}, "value": self.parse_expr(),
                              "named": True, "line": iline})
            else:
                items.append({"k": "Item", "value": self.parse_expr(), "line": iline})
            if not (self.accept("op", ",") or self.accept("op", ";")):
                break
        self.expect("op", "}")
        return {"k": "Table", "items": items, "line": line}


def parse(src):
    return Parser(src).parse_chunk()


def walk(node):
    """Every node in a tree, depth first."""
    if isinstance(node, dict):
        if "k" in node:
            yield node
        for value in node.values():
            yield from walk(value)
    elif isinstance(node, (list, tuple)):
        for value in node:
            yield from walk(value)


def unparse(node):
    """Lua source text for an expression node (normalized spacing), for diagnostics and pattern matching."""
    k = node["k"]
    if k == "Number":
        return node["text"]
    if k == "String":
        return '"' + node["value"].replace("\\", "\\\\").replace('"', '\\"').replace("\n", "\\n") + '"'
    if k == "Nil":
        return "nil"
    if k == "Bool":
        return "true" if node["value"] else "false"
    if k == "Vararg":
        return "..."
    if k == "Name":
        return node["name"]
    if k == "Paren":
        return "(" + unparse(node["expr"]) + ")"
    if k == "Index":
        if node.get("dot"):
            return unparse(node["obj"]) + "." + node["key"]["value"]
        return unparse(node["obj"]) + "[" + unparse(node["key"]) + "]"
    if k == "Call":
        return unparse(node["func"]) + "(" + ", ".join(unparse(a) for a in node["args"]) + ")"
    if k == "MethodCall":
        return unparse(node["obj"]) + ":" + node["name"] + "(" + ", ".join(unparse(a) for a in node["args"]) + ")"
    if k == "Unary":
        return node["op"] + (" " if node["op"] == "not" else "") + unparse(node["operand"])
    if k == "Binary":
        return unparse(node["left"]) + " " + node["op"] + " " + unparse(node["right"])
    if k == "Lambda":
        return "|" + ",".join(node["params"]) + "| " + unparse(node["body"])
    if k == "Function":
        return "function(" + ",".join(node["params"]) + ") <%d statements> end" % len(node["body"])
    if k == "Table":
        parts = []
        for item in node["items"]:
            if item["k"] == "Item":
                parts.append(unparse(item["value"]))
            elif item.get("named"):
                parts.append(item["key"]["value"] + " = " + unparse(item["value"]))
            else:
                parts.append("[" + unparse(item["key"]) + "] = " + unparse(item["value"]))
        return "{" + ", ".join(parts) + "}"
    return "<" + k + ">"
