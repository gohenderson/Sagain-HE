"""Lowers Java and C# method bodies to one pseudocode, so that a Java method and the C# ported
from it can be compared for what they do rather than how each language spells it.

Both languages are parsed with tree-sitter. The pseudocode drops what the port's rules change
on purpose and keeps the logic:

- types, modifiers, annotations, attributes, casts, generic arguments and `this.` go;
  `var x = ...` and `Foo x = ...` are both `let x = ...`;
- names compare as the port renames them (ARCHITECTURE.md, "Idiomatic C#"): case and
  underscores are ignored, `getX()` is the property `x`, `setX(v)` is `x = v`, `size()`,
  `length()` and `.Length` are `count`, `IFoo` is `foo`, Java's library types are .NET's
  (`Integer.MAX_VALUE` is `int.maxvalue`, `IllegalArgumentException` is `argumentexception`);
- `for (T x : xs)` and `foreach (var x in xs)` are both `for x in xs`; try-with-resources and
  `using` are both `using`; `synchronized` and `lock` are both `lock`; lambdas are `lambda`;
  `a ?? b` and `a == null ? b : a` are both `coalesce(a, b)`; `$"a{b}"` is `"a" + b`;
- the null guards the C# adds for CA1062 (`if (x is null) throw new ArgumentNullException(...)`,
  `ArgumentNullException.ThrowIfNull(x)`) and Java's `Objects.requireNonNull(x);` are dropped.

`lower(path_or_text, csharp)` parses a file; `Source.body(line, name, ...)` lowers one member.
"""

import re

try:
    import tree_sitter_c_sharp
    import tree_sitter_java
    from tree_sitter import Language, Parser
except ImportError as e:  # pragma: no cover
    raise SystemExit("logic diff needs tree-sitter: pip install -r tools/port-report/requirements-logic.txt") from e

_PARSERS = {}


def _parser(csharp):
    if csharp not in _PARSERS:
        lang = Language(tree_sitter_c_sharp.language() if csharp else tree_sitter_java.language())
        _PARSERS[csharp] = Parser(lang)
    return _PARSERS[csharp]


# Names: Java's library and .NET's, to one spelling. Keys and values are already normalized
# (lower case, no underscores).
CANON = {
    "integer": "int", "boolean": "bool", "character": "char", "object": "object",
    "arraylist": "list", "linkedlist": "list", "hashmap": "map", "dictionary": "map",
    "treemap": "sortedmap", "sorteddictionary": "sortedmap", "hashset": "set",
    "iterable": "enumerable", "enumerable": "enumerable", "enumerator": "iterator",
    "illegalargumentexception": "argumentexception",
    "illegalstateexception": "invalidoperationexception",
    "unsupportedoperationexception": "notsupportedexception",
    "nullpointerexception": "argumentnullexception",
    "indexoutofboundsexception": "argumentoutofrangeexception",
    "arrayindexoutofboundsexception": "indexoutofrangeexception",
    "classcastexception": "invalidcastexception", "assertionerror": "invalidoperationexception",
    "numberformatexception": "formatexception",
    "size": "count", "length": "count",
    "tostring": "tostring", "hashcode": "gethashcode", "iterator": "getenumerator",
    "close": "dispose", "minvalue": "minvalue", "maxvalue": "maxvalue",
    "stringbuilder": "stringbuilder",
}


def canon(name):
    """One spelling for a name of either language."""
    if re.match(r"I[A-Z][a-z]", name):  # IFoo is the port's Foo
        name = name[1:]
    n = name.lstrip("@").replace("_", "").replace("$", "").lower()
    return CANON.get(n, n)


GETTER = re.compile(r"([gG]et|[iI]s|[hH]as)([A-Z0-9].*)")  # Java's getX, C#'s GetX
SETTER = re.compile(r"[sS]et([A-Z0-9].*)")

DECLS = {
    False: ("method_declaration", "constructor_declaration", "compact_constructor_declaration"),
    True: ("method_declaration", "constructor_declaration", "property_declaration",
           "indexer_declaration", "operator_declaration", "conversion_operator_declaration",
           "destructor_declaration"),
}
COMMENTS = ("comment", "line_comment", "block_comment")
CS_PATTERNS = ("constant_pattern", "declaration_pattern", "recursive_pattern", "type_pattern",
               "or_pattern", "and_pattern", "relational_pattern", "negated_pattern", "var_pattern",
               "discard", "parenthesized_pattern")



def _has_arguments(args):
    """Whether a call's argument list has any arguments (comments aside)."""
    return args is not None and any(c.type not in COMMENTS for c in args.named_children)

class _Out:
    def __init__(self):
        self.lines = []  # [(indent, [tokens])]
        self.cur = []
        self.indent = 0

    def t(self, *tokens):
        self.cur.extend(tokens)

    def nl(self):
        if self.cur:
            self.lines.append((self.indent, self.cur))
            self.cur = []


NO_SPACE_BEFORE = {")", "]", ",", ".", "(", "[", ":", "?."}
NO_SPACE_AFTER = {"(", "[", ".", "?."}


def render(tokens):
    """Joins tokens with spaces only where they help reading."""
    out = []
    for tok in tokens:
        if out and tok not in NO_SPACE_BEFORE and out[-1] not in NO_SPACE_AFTER:
            out.append(" ")
        out.append(tok)
    return "".join(out)


class Source:
    """One parsed file."""

    def __init__(self, text, csharp, namespaces=(), type_renames=None):
        self.namespaces = namespaces
        self.type_renames = type_renames or {}
        if csharp:
            # "x is null" is "x == null", and tree-sitter misreads "x is not null && y"
            text = re.sub(r"\bis\s+not\s+null\b", "!= null", text)
            text = re.sub(r"\bis\s+null\b", "== null", text)
        self.text = text.encode("utf-8")
        self.csharp = csharp
        self.tree = _parser(csharp).parse(self.text)
        self.decls = []  # (first line, last line, node)
        stack = [self.tree.root_node]
        while stack:
            n = stack.pop()
            if n.type in DECLS[csharp]:
                self.decls.append((n.start_point[0] + 1, n.end_point[0] + 1, n))
            stack.extend(n.children)
        self.guards = 0

    def find(self, line, name):
        """The declaration of the member called name nearest line."""
        want = canon(name.rstrip("()"))
        best = None
        for first, last, n in self.decls:
            nm = n.child_by_field_name("name")
            nname = "this" if n.type == "indexer_declaration" else (nm.text.decode() if nm else "")
            if n.type in ("operator_declaration", "conversion_operator_declaration"):
                nname = "operator"
            if canon(nname) != want and not (want.startswith("operator") and nname == "operator") \
                    and not (want == "this[]" and nname == "this"):
                continue
            d = 0 if first <= line <= last else min(abs(first - line), abs(last - line)) + 1
            if best is None or d < best[0]:
                best = (d, n)
        return best[1] if best and best[0] <= 3 else None

    def params(self, line, name, accessor=None):
        """The member's parameter names (canon), in order; a property setter's is "value"."""
        node = self.find(line, name)
        if node is None:
            return []
        if node.type == "property_declaration":
            return ["value"] if accessor == "set" else []
        plist = node.child_by_field_name("parameters")
        out = []
        for c in plist.named_children if plist is not None else []:
            nm = c.child_by_field_name("name")
            if nm is None and c.type == "spread_parameter":
                d = next((k for k in c.named_children if k.type == "variable_declarator"), None)
                nm = d.child_by_field_name("name") if d is not None else None
            if nm is not None:
                out.append(canon(nm.text.decode()))
        return out

    def body(self, line, name, accessor=None):
        """Lowers the member called name declared at line: a list of (indent, tokens), or None
        when it has no body. accessor: "get" or "set" to take that accessor of a property."""
        node = self.find(line, name)
        if node is None:
            return None
        lw = _Lowerer(self.csharp, self.namespaces, self.type_renames)
        lw.lower_member(node, accessor)
        lw.o.nl()
        self.guards += lw.guards
        lw.o.lines = _merge_cases([(i, _tidy(_unalias(toks, lw.alias))) for i, toks in lw.o.lines])
        if not lw.o.lines and not lw.had_body:
            return None
        return lw.o.lines


class _Lowerer:
    def __init__(self, csharp, namespaces=(), type_renames=None):
        self.cs = csharp
        self.namespaces = namespaces
        self.type_renames = type_renames or {}
        self.o = _Out()
        self.guards = 0
        self.had_body = False
        self.alias = {}  # a name a pattern binds -> the variable it tests

    # -- members -------------------------------------------------------------------------------

    def lower_member(self, n, accessor):
        if n.type in ("property_declaration", "indexer_declaration"):
            value = n.child_by_field_name("value")
            if value is not None and value.type == "arrow_expression_clause":
                self.had_body = True
                self.returning(["return"], _arrow_expr(value))
                return
            acc = n.child_by_field_name("accessors")
            if acc is None:
                return
            for a in acc.named_children:
                if a.type != "accessor_declaration":
                    continue
                kind = a.child_by_field_name("name")
                kind = kind.text.decode() if kind else ""
                if accessor and kind != accessor and not (accessor == "set" and kind == "init"):
                    continue
                if accessor is None and kind != "get":
                    continue
                body = a.child_by_field_name("body")
                if body is None:
                    continue
                self.had_body = True
                if body.type == "arrow_expression_clause":
                    if kind == "get":
                        self.returning(["return"], _arrow_expr(body))
                    else:
                        self.expr(_arrow_expr(body))
                else:
                    self.block_body(body)
                return
            return
        # constructor initializers: Java's super(...)/this(...) is the first statement of the
        # body; C#'s ": base(...)" comes before it.
        for c in n.named_children:
            if c.type == "constructor_initializer":
                self.had_body = True
                kw = "this" if any(k.type == "this" for k in c.children) else "super"
                args = next((k for k in c.named_children if k.type == "argument_list"), None)
                if kw == "super" and not _has_arguments(args):
                    continue  # ": base()" is what C# does anyway
                self.o.t(kw)
                self.args(args)
                self.o.nl()
        body = n.child_by_field_name("body")
        if body is None:
            return
        self.had_body = True
        if body.type == "arrow_expression_clause":
            returns = n.child_by_field_name("returns") or n.child_by_field_name("type")
            if n.type == "method_declaration" and returns is not None and returns.text == b"void" \
                    or n.type in ("constructor_declaration", "destructor_declaration"):
                self.expr(_arrow_expr(body))
            else:
                self.returning(["return"], _arrow_expr(body))
            return
        self.block_body(body)

    def block_body(self, block):
        for c in block.named_children:
            self.stmt(c)

    # -- statements ----------------------------------------------------------------------------

    def nested(self, n):
        """A statement in its own indented block."""
        self.o.nl()
        self.o.indent += 1
        if n is not None:
            if n.type in ("block", "constructor_body"):
                self.block_body(n)
            else:
                self.stmt(n)
        self.o.nl()
        self.o.indent -= 1

    def stmt(self, n):
        t = n.type
        o = self.o
        if t in COMMENTS or t in ("empty_statement", ";"):
            return
        if self.is_guard(n):
            self.guards += 1
            return
        o.nl()
        if t in ("block", "constructor_body", "checked_statement", "unsafe_statement", "fixed_statement"):
            inner = n if t in ("block", "constructor_body") else next(
                (c for c in n.named_children if c.type == "block"), None)
            if inner is not None:
                self.block_body(inner)
            return
        if t == "explicit_constructor_invocation":
            ctor = n.child_by_field_name("constructor")
            kw = "this" if ctor is not None and ctor.type == "this" else "super"
            args = n.child_by_field_name("arguments")
            if kw == "super" and not _has_arguments(args):
                return  # "super()" is what Java does anyway, and C# too
            o.t(kw)
            self.args(args)
        elif t == "local_variable_declaration":
            self.declarators(n)
        elif t == "local_declaration_statement":
            if any(c.type == "using" for c in n.children):
                o.t("using")
            decl = next((c for c in n.named_children if c.type == "variable_declaration"), None)
            if decl is not None:
                self.declarators(decl)
        elif t == "expression_statement":
            for c in n.named_children:
                if c.type == "assignment_expression" and self.null_assign(c):
                    continue
                if c.type == "assignment_expression" and c.child_by_field_name("operator") is not None \
                        and c.child_by_field_name("operator").text == b"=" \
                        and _unparen(c.child_by_field_name("right")).type in ("ternary_expression", "conditional_expression"):
                    lw = _Lowerer(self.cs, self.namespaces, self.type_renames)
                    lw.expr(c.child_by_field_name("left"))
                    self.returning(lw.o.cur + ["="], c.child_by_field_name("right"))
                    continue
                if c.type not in COMMENTS:
                    self.expr(c)
        elif t == "if_statement":
            cons = n.child_by_field_name("consequence")
            alt = n.child_by_field_name("alternative")
            if alt is not None and alt.type == "else_clause":  # newer grammars
                alt = alt.named_children[-1]
            o.t("if")
            self.expr(_unparen(n.child_by_field_name("condition")))
            while alt is None and _only_if(cons) is not None:
                # "if (a) { if (b) ... }" is "if (a && b) ..."
                cons = _only_if(cons)
                o.t("&&")
                self.expr(_unparen(cons.child_by_field_name("condition")))
                n, cons = cons, cons.child_by_field_name("consequence")
            self.nested(cons)
            if alt is not None:
                if _ends_in_jump(cons):
                    # "if (c) return a; else ..." is "if (c) return a; ...": one spelling
                    self.stmt(alt)
                else:
                    o.t("else")
                    self.nested(alt)
        elif t == "while_statement":
            o.t("while")
            self.expr(_unparen(n.child_by_field_name("condition")))
            self.nested(n.child_by_field_name("body"))
        elif t == "do_statement":
            o.t("do")
            self.nested(n.child_by_field_name("body"))
            o.t("while")
            self.expr(_unparen(n.child_by_field_name("condition")))
        elif t == "for_statement":
            self.for_stmt(n)
        elif t == "enhanced_for_statement":
            o.t("for", canon(n.child_by_field_name("name").text.decode()), "in")
            self.expr(n.child_by_field_name("value"))
            self.nested(n.child_by_field_name("body"))
        elif t == "foreach_statement":
            o.t("for")
            left = n.child_by_field_name("left")
            self.expr(left)
            o.t("in")
            self.expr(n.child_by_field_name("right"))
            self.nested(n.child_by_field_name("body"))
        elif t == "return_statement":
            value = next((c for c in n.named_children if c.type not in COMMENTS), None)
            self.returning(["return"], value)
        elif t == "throw_statement":
            o.t("throw")
            for c in n.named_children:
                if c.type not in COMMENTS:
                    self.expr(c)
        elif t in ("break_statement", "continue_statement"):
            o.t(t.split("_")[0])
        elif t == "yield_statement":
            o.t("yield")
            if any(c.type == "break" for c in n.children):
                o.t("break")
            for c in n.named_children:
                if c.type not in COMMENTS:
                    self.expr(c)
        elif t in ("try_statement", "try_with_resources_statement"):
            self.try_stmt(n)
        elif t == "using_statement":
            o.t("using")
            for c in n.named_children:
                if c.type == "variable_declaration":
                    self.declarators(c, keyword=None)
                elif c != n.child_by_field_name("body") and c.type not in COMMENTS:
                    self.expr(c)
            self.nested(n.child_by_field_name("body"))
        elif t in ("synchronized_statement", "lock_statement"):
            o.t("lock")
            parts = [c for c in n.named_children if c.type not in COMMENTS]
            self.expr(_unparen(parts[0]))
            self.nested(parts[-1])
        elif t in ("switch_expression", "switch_statement") and self.is_statement_switch(n):
            self.switch(n)
        elif t == "labeled_statement":
            parts = [c for c in n.named_children if c.type not in COMMENTS]
            o.t(canon(parts[0].text.decode()) + ":")
            o.nl()
            for p in parts[1:]:
                self.stmt(p)
        elif t == "assert_statement":
            o.t("assert")
            for c in n.named_children:
                self.expr(c)
        elif t == "local_function_statement":
            o.t("def", canon(n.child_by_field_name("name").text.decode()))
            self.params(n.child_by_field_name("parameters"))
            body = n.child_by_field_name("body")
            if body is not None and body.type == "arrow_expression_clause":
                o.nl()
                o.indent += 1
                o.t("return")
                self.expr(_arrow_expr(body))
                o.nl()
                o.indent -= 1
            else:
                self.nested(body)
        elif t in ("class_declaration", "local_class_declaration", "record_declaration",
                   "interface_declaration", "enum_declaration"):
            o.t("class", canon(n.child_by_field_name("name").text.decode()))
            self.class_body(n.child_by_field_name("body"))
        else:
            self.expr(n)
        o.nl()

    def returning(self, prefix, value):
        """prefix value, where value is a switch or ternary: one statement per arm, so that
        "return c ? a : b" reads like "if (c) return a; return b;" and "return x switch {...}"
        like a switch statement that returns in each case."""
        o = self.o
        v = _unparen(value)
        if v is not None and v.type in ("ternary_expression", "conditional_expression") \
                and _coalesce(*(v.child_by_field_name(f) for f in ("condition", "consequence", "alternative"))) is None:
            # "return c ? a : b" is "if (c) return a; return b;", and "x = c ? a : b" is
            # "if (c) x = a; else x = b;"
            o.nl()
            o.t("if")
            self.expr(_unparen(v.child_by_field_name("condition")))
            o.nl()
            o.indent += 1
            self.returning(prefix, v.child_by_field_name("consequence"))
            o.nl()
            o.indent -= 1
            if prefix != ["return"]:
                o.t("else")
                o.nl()
                o.indent += 1
                self.returning(prefix, v.child_by_field_name("alternative"))
                o.nl()
                o.indent -= 1
            else:
                self.returning(prefix, v.child_by_field_name("alternative"))
            return
        if v is not None and v.type == "switch_expression":
            self.switch_expr(v, prefix)
            return
        if v is not None and v.type == "throw_expression":
            self.expr(v)
            return
        if v is not None and v.type == "assignment_expression" and self.null_assign(v):
            o.t(*prefix)
            self.expr(v.child_by_field_name("left"))
            return
        o.t(*prefix)
        self.expr(value)

    def null_assign(self, v):
        """C#'s "x ??= v" as Java writes it: "if (x == null) x = v". True if v was one."""
        op = v.child_by_field_name("operator")
        if op is None or op.text != b"??=":
            return False
        o = self.o
        o.nl()
        o.t("if")
        self.expr(v.child_by_field_name("left"))
        o.t("==", "null")
        o.nl()
        o.indent += 1
        self.expr(v.child_by_field_name("left"))
        o.t("=")
        self.expr(v.child_by_field_name("right"))
        o.nl()
        o.indent -= 1
        return True

    def is_statement_switch(self, n):
        return n.type == "switch_statement" or (not self.cs and n.parent is not None and n.parent.type in (
            "block", "constructor_body", "switch_block_statement_group", "switch_rule"))

    def is_guard(self, n):
        """A null check that only throws ArgumentNullException, which the C# adds (CA1062), or
        Java's Objects.requireNonNull(x) as a statement."""
        text = n.text.decode(errors="replace")
        if n.type == "assert_statement":
            return True  # Java's asserts are off unless asked for; the port drops or keeps them
        if n.type == "expression_statement":
            return bool(re.match(r"\s*(ArgumentNullException\.ThrowIfNull|Objects\.requireNonNull|GC\.SuppressFinalize"
                                 r"|(System\.Diagnostics\.)?Debug\.Assert)\s*\(", text))
        if n.type == "if_statement" and n.child_by_field_name("alternative") is None:
            cons = n.child_by_field_name("consequence")
            ctext = cons.text.decode(errors="replace") if cons else ""
            if re.match(r"\s*\{?\s*throw\s+new\s+ArgumentNullException\s*\(\s*nameof\s*\(", ctext):
                return True
        return False

    def for_stmt(self, n):
        o = self.o
        o.t("for", "(")
        inside = False
        body = n.child_by_field_name("body")
        for c in n.children:
            if c.type == "(" and not inside:
                inside = True
                continue
            if not inside or c == body:
                continue
            if c.type == ")":
                break
            if c.type == ";":
                o.t(";")
            elif c.type == ",":
                o.t(",")
            elif c.type in ("local_variable_declaration", "variable_declaration"):
                self.declarators(c, keyword=None)
                if c.text.decode().rstrip().endswith(";"):
                    o.t(";")
            elif c.is_named and c.type not in COMMENTS:
                self.expr(c)
        o.t(")")
        self.nested(body)

    def try_stmt(self, n):
        o = self.o
        res = n.child_by_field_name("resources")
        o.t("try")
        o.nl()
        o.indent += 1
        if res is not None:
            for r in res.named_children:
                if r.type == "resource":
                    o.t("using")
                    name = r.child_by_field_name("name")
                    value = r.child_by_field_name("value")
                    if name is not None:
                        o.t(canon(name.text.decode()), "=")
                    self.expr(value if value is not None else r.named_children[-1])
                    o.nl()
        body = n.child_by_field_name("body")
        if body is not None:
            self.block_body(body)
        o.nl()
        o.indent -= 1
        for c in n.named_children:
            if c.type == "catch_clause":
                o.t("catch")
                for k in c.named_children:
                    if k.type == "catch_formal_parameter":
                        ct = next((x for x in k.named_children if x.type == "catch_type"), None)
                        types = [x for x in (ct.named_children if ct else []) if x.type not in COMMENTS]
                        for i, x in enumerate(types):
                            if i:
                                o.t("|")
                            o.t(self.tname(x))
                    elif k.type == "catch_declaration":
                        ty = k.child_by_field_name("type")
                        if ty is not None:
                            o.t(self.tname(ty))
                    elif k.type == "catch_filter_clause":
                        o.t("when")
                        for x in k.named_children:
                            self.expr(_unparen(x))
                self.nested(c.child_by_field_name("body"))
            elif c.type == "finally_clause":
                o.t("finally")
                self.nested(next((x for x in c.named_children if x.type == "block"), None))

    def switch(self, n, prefix=("yield",)):
        o = self.o
        prefix = list(prefix)
        o.t("switch")
        cond = n.child_by_field_name("condition") or n.child_by_field_name("value")
        self.expr(_unparen(cond))
        o.nl()
        body = n.child_by_field_name("body")
        o.indent += 1
        for g in body.named_children if body else []:
            if g.type in COMMENTS:
                continue
            if g.type in ("switch_block_statement_group", "switch_rule", "switch_section"):
                stmts = []
                for c in g.named_children:
                    if c.type == "switch_label":
                        self.case_label(c)
                    elif self.cs and c.type in CS_PATTERNS:
                        o.t("case")
                        self.pattern(c, _unparen(cond))
                        o.t(":")
                        o.nl()
                    elif self.cs and c.type == "when_clause":
                        o.cur[-1:-1] = []
                        o.t("when")
                        for x in c.named_children:
                            self.expr(x)
                        o.nl()
                    elif c.type in COMMENTS:
                        continue
                    else:
                        stmts.append(c)
                if self.cs and any(k.type == "default" for k in g.children) and not any(
                        k.type == "switch_label" for k in g.named_children):
                    o.t("default", ":")
                    o.nl()
                o.indent += 1
                if stmts and stmts[-1].type == "break_statement" and not any(
                        k.type == "identifier" for k in stmts[-1].named_children):
                    stmts = stmts[:-1]  # C# needs the break Java leaves out at the end
                for s in stmts:
                    if g.type == "switch_rule" and s.type == "expression_statement":
                        o.nl()
                        e = s.named_children[0]
                        if prefix == ["yield"] and _is_statement_rule(n):
                            self.expr(e)
                        else:
                            self.returning(prefix, e)
                        o.nl()
                    elif g.type == "switch_rule" and s.type == "throw_statement":
                        self.stmt(s)
                    elif g.type == "switch_rule" and s.type == "block":
                        self.block_body(s)
                    elif s.type == "yield_statement" and prefix != ["yield"]:
                        o.nl()
                        self.returning(prefix, next((c for c in s.named_children if c.type not in COMMENTS), None))
                        o.nl()
                    else:
                        self.stmt(s)
                o.nl()
                o.indent -= 1
        o.indent -= 1

    def case_label(self, c):
        o = self.o
        if any(k.type == "default" for k in c.children):
            o.t("default", ":")
        else:
            o.t("case")
            for i, k in enumerate(x for x in c.named_children if x.type not in COMMENTS):
                if i:
                    o.t(",")
                self.expr(k)
            o.t(":")
        o.nl()

    def declarators(self, n, keyword="let"):
        o = self.o
        decls = [c for c in n.named_children if c.type == "variable_declarator"]
        first = True
        for d in decls:
            name = d.child_by_field_name("name")
            name = canon(name.text.decode()) if name else "?"
            value = d.child_by_field_name("value")
            if value is None:
                after = False
                for c in d.children:
                    if c.type == "=":
                        after = True
                    elif after and c.is_named:
                        value = c
                        break
            if value is None and keyword == "let":
                continue  # "T x;": the assignments that follow say it all
            if not first:
                o.nl() if keyword else o.t(",")
            first = False
            if keyword == "let":
                # "let x = v" is "x = v": whether the port declares the variable where the Java
                # does (or with var) isn't logic.
                self.returning([name, "="], value)
                continue
            if keyword:
                o.t(keyword)
            o.t(name)
            if value is not None:
                o.t("=")
                self.expr(value)

    def class_body(self, body):
        """An anonymous or local class: its methods, lowered."""
        o = self.o
        o.nl()
        o.indent += 1
        for m in body.named_children if body else []:
            if m.type in DECLS[self.cs]:
                name = m.child_by_field_name("name")
                o.t("def", canon(name.text.decode()) if name else "?")
                o.nl()
                o.indent += 1
                self.lower_member(m, None)
                o.nl()
                o.indent -= 1
            elif m.type == "field_declaration":
                self.declarators(next((c for c in m.named_children if c.type in (
                    "variable_declarator", "variable_declaration")), m) if self.cs else m)
                o.nl()
        o.nl()
        o.indent -= 1

    # -- expressions ---------------------------------------------------------------------------

    def tname(self, n):
        """A type's simple name, without generics or array marks."""
        if n is None:
            return "?"
        if n.type in ("generic_type", "generic_name"):
            n = n.named_children[0]
        if n.type in ("array_type",):
            return self.tname(n.child_by_field_name("element") or n.child_by_field_name("type")) + "[]"
        if n.type in ("nullable_type",):
            return self.tname(n.named_children[0])
        if n.type in ("scoped_type_identifier", "qualified_name"):
            return self.tname(n.named_children[-1])
        raw = n.text.decode()
        name = canon(raw)
        return self.type_renames.get(name, name) if re.match(r"[A-Z]\w*[a-z]", raw) else name

    def args(self, n):
        o = self.o
        o.t("(")
        first = True
        for c in n.named_children if n is not None else []:
            if c.type in COMMENTS:
                continue
            if not first:
                o.t(",")
            first = False
            if c.type == "argument":
                inner = [k for k in c.named_children if k.type not in COMMENTS]
                value = inner[-1] if inner else c
                if value.type == "declaration_expression":  # out var x
                    nm = value.child_by_field_name("name")
                    o.t(canon(nm.text.decode()) if nm else "?")
                else:
                    self.expr(value)
            else:
                self.expr(c)
        o.t(")")

    def params(self, n):
        o = self.o
        o.t("(")
        names = []
        if n is not None:
            if n.type in ("identifier", "implicit_parameter"):
                names = [n]
            else:
                for c in n.named_children:
                    if c.type in ("identifier", "implicit_parameter"):
                        names.append(c)
                    else:
                        nm = c.child_by_field_name("name")
                        if nm is not None:
                            names.append(nm)
                        elif c.type == "inferred_parameters":
                            names.extend(c.named_children)
        for i, nm in enumerate(names):
            if i:
                o.t(",")
            o.t(canon(nm.text.decode()))
        o.t(")")

    def bind(self, name, subject):
        """Records that a pattern's name stands for subject, a plain variable. True if it does."""
        if subject is None or subject.type not in ("identifier", "field_access", "member_access_expression", "this"):
            return False
        text = _Lowerer(self.cs, self.namespaces, self.type_renames)
        text.expr(subject)
        if len(text.o.cur) != 1:
            return False
        self.alias[canon(name.text.decode())] = text.o.cur[0]
        return True

    def pattern(self, p, subject=None):
        o = self.o
        t = p.type
        if t == "constant_pattern":
            inner = p.named_children[0] if p.named_children else p
            if inner.type == "identifier" and inner.text[:1].isupper():
                o.t(self.tname(inner))
            else:
                self.expr(inner)
        elif t == "declaration_pattern":
            o.t(self.tname(p.child_by_field_name("type")))
            nm = p.child_by_field_name("name")
            if nm is not None and not self.bind(nm, subject):
                o.t(canon(nm.text.decode()))
        elif t == "type_pattern":
            o.t(self.tname(p.named_children[0]))
        elif t == "negated_pattern":
            o.t("not")
            self.pattern(p.named_children[-1])
        elif t in ("or_pattern", "and_pattern"):
            ps = p.named_children
            self.pattern(ps[0])
            o.t("," if t == "or_pattern" else "and")
            self.pattern(ps[-1])
        elif t == "discard":
            o.t("default")
        elif t == "parenthesized_pattern":
            self.pattern(p.named_children[0])
        else:
            self.expr(p)

    def expr(self, n):
        if n is None:
            return
        o = self.o
        t = n.type
        if t in COMMENTS:
            return
        if t in ("identifier", "type_identifier", "implicit_parameter"):
            name = n.text.decode()
            o.t(self.type_renames.get(canon(name), canon(name)) if re.match(r"[A-Z]\w*[a-z]", name) else canon(name))
        elif t in ("this",):
            o.t("this")
        elif t in ("super", "base"):
            o.t("super")
        elif t in ("predefined_type", "integral_type", "floating_point_type", "boolean_type", "void_type"):
            o.t(canon(n.text.decode()))
        elif t in ("generic_name", "generic_type", "scoped_type_identifier", "qualified_name",
                   "array_type", "nullable_type"):
            o.t(self.tname(n))
        elif t in ("field_access", "member_access_expression"):
            obj = n.child_by_field_name("object") or n.child_by_field_name("expression")
            name = n.child_by_field_name("field") or n.child_by_field_name("name")
            if obj is not None and obj.type != "this" and not (
                    self.cs and obj.text.decode().replace(" ", "").removeprefix("global::") in self.namespaces):
                self.expr(obj)  # (a namespace, Sagain.Functions.Registry.X, isn't)
                o.t(".")
            o.t(self.tname(name) if name is not None else "?")
        elif t == "method_invocation":
            self.java_call(n)
        elif t == "invocation_expression":
            self.cs_call(n)
        elif t in ("object_creation_expression", "implicit_object_creation_expression"):
            o.t("new")
            ty = n.child_by_field_name("type")
            if ty is not None:
                o.t(self.tname(ty))
            args = n.child_by_field_name("arguments") or next(
                (c for c in n.named_children if c.type == "argument_list"), None)
            self.args(args)
            body = next((c for c in n.named_children if c.type == "class_body"), None)
            if body is not None:
                self.class_body(body)
            init = n.child_by_field_name("initializer") or next(
                (c for c in n.named_children if c.type == "initializer_expression"), None)
            if init is not None:
                self.expr(init)
        elif t in ("array_creation_expression", "implicit_array_creation_expression",
                   "stackalloc_expression"):
            init = next((c for c in n.named_children if c.type in ("array_initializer", "initializer_expression")), None)
            if init is not None:
                self.expr(init)
            else:
                o.t("newarray")
                dims = [c for c in n.named_children if c.type in ("dimensions_expr",)]
                if not dims:  # C#: new int[n]
                    ty = n.child_by_field_name("type")
                    rank = ty.child_by_field_name("rank") if ty is not None else None
                    dims = [rank] if rank is not None else []
                o.t("(")
                for i, d in enumerate(dims):
                    for k, c in enumerate(x for x in d.named_children if x.type not in COMMENTS):
                        if i or k:
                            o.t(",")
                        self.expr(c.named_children[0] if c.type == "argument" else c)
                o.t(")")
        elif t in ("array_initializer", "initializer_expression", "collection_expression"):
            o.t("[")
            for i, c in enumerate(x for x in n.named_children if x.type not in COMMENTS):
                if i:
                    o.t(",")
                self.expr(c)
            o.t("]")
        elif t in ("array_access", "element_access_expression"):
            arr = n.child_by_field_name("array") or n.child_by_field_name("expression")
            self.expr(arr)
            idx = n.child_by_field_name("index") or n.child_by_field_name("subscript")
            o.t("[")
            if idx is not None and idx.type == "bracketed_argument_list":
                for i, c in enumerate(idx.named_children):
                    if i:
                        o.t(",")
                    self.expr(c.named_children[0] if c.type == "argument" and c.named_children else c)
            else:
                self.expr(idx)
            o.t("]")
        elif t == "cast_expression":
            self.expr(n.child_by_field_name("value"))
        elif t == "instanceof_expression":
            self.expr(n.child_by_field_name("left"))
            o.t("is", self.tname(n.child_by_field_name("right")))
            nm = n.child_by_field_name("name")
            if nm is not None and not self.bind(nm, n.child_by_field_name("left")):
                o.t(canon(nm.text.decode()))
            pat = n.child_by_field_name("pattern")
            if pat is not None and nm is None and n.child_by_field_name("right") is None:
                self.expr(pat)
        elif t == "is_pattern_expression":
            # ("x is null" and "x is not null" were made == and != before parsing.)
            subject = n.child_by_field_name("expression")
            p = n.child_by_field_name("pattern")
            if p.type == "negated_pattern" and p.named_children:
                # "x is not T" is Java's "!(x instanceof T)"
                o.t("!", "(")
                self.expr(subject)
                o.t("is")
                self.pattern(p.named_children[-1], subject)
                o.t(")")
            else:
                self.expr(subject)
                o.t("is")
                self.pattern(p, subject)
        elif t == "is_expression":
            self.expr(n.child_by_field_name("left"))
            o.t("is", self.tname(n.child_by_field_name("right")))
        elif t == "as_expression":
            o.t("as", "(")
            self.expr(n.child_by_field_name("left"))
            o.t(",", self.tname(n.child_by_field_name("right")), ")")
        elif t == "binary_expression":
            op = n.child_by_field_name("operator")
            if op is not None and op.type == "??" and re.match(
                    r"throw\s+new\s+ArgumentNullException", n.child_by_field_name("right").text.decode()):
                self.expr(n.child_by_field_name("left"))  # a null guard (CA1062)
            elif op is not None and op.type == "??":
                o.t("coalesce", "(")
                self.expr(n.child_by_field_name("left"))
                o.t(",")
                self.expr(n.child_by_field_name("right"))
                o.t(")")
            else:
                self.expr(n.child_by_field_name("left"))
                o.t(op.text.decode() if op is not None else "?")
                self.expr(n.child_by_field_name("right"))
        elif t in ("ternary_expression", "conditional_expression"):
            c, a, b = (n.child_by_field_name(f) for f in ("condition", "consequence", "alternative"))
            co = _coalesce(c, a, b)
            if co is not None:
                o.t("coalesce", "(")
                self.expr(co[0])
                o.t(",")
                self.expr(co[1])
                o.t(")")
            else:
                self.expr(c)
                o.t("?")
                self.expr(a)
                o.t(":")
                self.expr(b)
        elif t == "postfix_unary_expression" and n.children[-1].type == "!":
            self.expr(n.named_children[0])  # null-forgiving
        elif t == "parenthesized_expression":
            inner = [c for c in n.named_children if c.type not in COMMENTS]
            if len(inner) == 1 and (inner[0].type in (
                    "identifier", "parenthesized_expression", "cast_expression", "this", "field_access",
                    "member_access_expression", "method_invocation", "invocation_expression",
                    "postfix_unary_expression") or _redundant_parens(n, inner[0])):
                self.expr(inner[0])
            else:
                o.t("(")
                for c in inner:
                    self.expr(c)
                o.t(")")
        elif t == "lambda_expression":
            o.t("lambda")
            self.params(n.child_by_field_name("parameters"))
            body = n.child_by_field_name("body")
            if body is not None and body.type == "block":
                self.nested(body)
            else:
                o.t(":")
                self.expr(body)
        elif t == "anonymous_method_expression":
            o.t("lambda")
            self.params(n.child_by_field_name("parameters"))
            self.nested(next((c for c in n.named_children if c.type == "block"), None))
        elif t == "method_reference":
            parts = [c for c in n.children if c.type not in COMMENTS and c.type != "::"]
            if parts and parts[-1].type == "new":
                o.t("new", self.tname(parts[0]))
            else:
                for i, c in enumerate(parts):
                    if i:
                        o.t(".")
                    if c.type == "identifier" and i == len(parts) - 1:
                        o.t(_member_name(c.text.decode(), 0))
                    else:
                        self.expr(c)
        elif t == "class_literal":
            o.t("typeof", "(", self.tname(n.named_children[0]), ")")
        elif t == "typeof_expression":
            o.t("typeof", "(", self.tname(n.child_by_field_name("type") or n.named_children[0]), ")")
        elif t in ("string_literal", "verbatim_string_literal", "raw_string_literal", "text_block"):
            o.t(_string_token(n))
        elif t == "interpolated_string_expression":
            self.interpolated(n)
        elif t == "character_literal":
            o.t(n.text.decode())
        elif t in ("decimal_integer_literal", "hex_integer_literal", "octal_integer_literal",
                   "binary_integer_literal", "decimal_floating_point_literal", "integer_literal",
                   "real_literal", "hex_floating_point_literal"):
            o.t(_number(n.text.decode()))
        elif t in ("null_literal",):
            o.t("null")
        elif t in ("true", "false", "boolean_literal"):
            o.t(n.text.decode())
        elif t == "conditional_access_expression":
            self.expr(n.child_by_field_name("condition") or n.named_children[0])
            o.t("?.")
            for c in n.named_children[1:]:
                if c.type == "member_binding_expression":
                    o.t(self.tname(c.child_by_field_name("name")))
                elif c.type == "element_binding_expression":
                    self.expr(c)
                else:
                    self.expr(c)
        elif t == "member_binding_expression":
            o.t(".", self.tname(n.child_by_field_name("name")))
        elif t == "throw_expression":
            o.t("throw")
            for c in n.named_children:
                self.expr(c)
        elif t in ("default_expression",):
            o.t("default")
        elif t == "switch_expression":
            self.switch_expr(n)
        elif t == "assignment_expression":
            self.expr(n.child_by_field_name("left"))
            op = n.child_by_field_name("operator")
            o.t(op.text.decode() if op is not None else "=")
            self.expr(n.child_by_field_name("right"))
        elif t in ("declaration_expression",):
            nm = n.child_by_field_name("name")
            o.t(canon(nm.text.decode()) if nm else "?")
        elif t in ("checked_expression",):
            for c in n.named_children:
                self.expr(c)
        elif t in ("switch_block_statement_group", "block"):
            self.nested(n)
        elif n.child_count == 0:
            o.t(n.text.decode())
        else:
            for c in n.children:
                if c.is_named:
                    self.expr(c)
                elif c.type not in (";",):
                    o.t(c.type)

    def switch_expr(self, n, prefix=("yield",)):
        """Java's switch expression, or C#'s: one arm per line, each arm's value after prefix."""
        o = self.o
        prefix = list(prefix)
        if not self.cs:
            self.switch(n, prefix)
            return
        subject = n.named_children[0]
        o.t("switch")
        self.expr(subject)
        o.nl()
        o.indent += 1
        for arm in n.named_children[1:]:
            if arm.type != "switch_expression_arm":
                continue
            parts = [c for c in arm.named_children if c.type not in COMMENTS]
            if parts and parts[0].type == "discard":
                o.t("default", ":")
            else:
                o.t("case")
                self.pattern(parts[0], subject)
                o.t(":")
            for c in parts[1:-1]:
                if c.type == "when_clause":
                    o.cur.insert(len(o.cur) - 1, "when")
                    for x in c.named_children:
                        o.cur.pop()
                        self.expr(x)
                        o.t(":")
            o.nl()
            o.indent += 1
            if parts[-1].type == "throw_expression":
                self.expr(parts[-1])
            else:
                self.returning(prefix, parts[-1])
            o.nl()
            o.indent -= 1
        o.indent -= 1

    def interpolated(self, n):
        o = self.o
        first = True
        for c in n.named_children:
            if c.type in ("string_content", "interpolation"):
                if not first:
                    o.t("+")
                first = False
                if c.type == "string_content":
                    o.t('"' + c.text.decode() + '"')
                else:
                    inner = [k for k in c.named_children if k.type not in (
                        "interpolation_brace", "interpolation_alignment_clause", "interpolation_format_clause")]
                    for k in inner:
                        self.expr(k)
        if first:
            o.t('""')

    def java_call(self, n):
        o = self.o
        obj = n.child_by_field_name("object")
        name = n.child_by_field_name("name").text.decode()
        args = n.child_by_field_name("arguments")
        argc = len([c for c in args.named_children if c.type not in COMMENTS]) if args else 0
        if obj is not None and obj.type != "this":
            self.expr(obj)
            o.t(".")
        s = SETTER.match(name)
        if s and argc == 1:
            o.t(canon(s.group(1)), "=")
            self.expr([c for c in args.named_children if c.type not in COMMENTS][0])
            return
        if name == "equals" and argc == 1 and obj is not None:
            # a.equals(b) is the port's a == b (or a.Equals(b), lowered the same)
            if o.cur and o.cur[-1] == ".":
                o.cur.pop()
            o.t("==")
            self.expr([c for c in args.named_children if c.type not in COMMENTS][0])
            return
        if name in ("get", "charAt") and argc == 1 and obj is not None:
            # list.get(i), map.get(k): the C# indexer
            if o.cur and o.cur[-1] == ".":
                o.cur.pop()
            o.t("[")
            self.expr([c for c in args.named_children if c.type not in COMMENTS][0])
            o.t("]")
            return
        if argc == 0 and (GETTER.match(name) or name in ("size", "length")):
            o.t(_member_name(name, 0))
            return
        o.t(_member_name(name, argc))
        self.args(args)

    def cs_call(self, n):
        o = self.o
        fn = n.child_by_field_name("function")
        args = n.child_by_field_name("arguments")
        if fn is not None and fn.type == "identifier" and fn.text == b"nameof":
            inner = args.named_children[0] if args and args.named_children else None
            o.t('"' + (inner.text.decode().split(".")[-1] if inner is not None else "") + '"')
            return
        argv = [c for c in args.named_children if c.type not in COMMENTS] if args is not None else []
        if fn is not None and fn.type == "member_access_expression" and len(argv) == 1 \
                and fn.child_by_field_name("name").text == b"Equals" \
                and fn.child_by_field_name("expression").text not in (b"object", b"string", b"Object", b"String"):
            self.expr(fn.child_by_field_name("expression"))
            o.t("==")
            self.expr(argv[0].named_children[-1] if argv[0].type == "argument" and argv[0].named_children else argv[0])
            return
        if fn is not None and fn.type in ("member_access_expression", "identifier"):
            # C#'s GetX() and SetX(v) read as Java's getX() and setX(v) do
            name_node = fn.child_by_field_name("name") if fn.type == "member_access_expression" else fn
            name = name_node.text.decode() if name_node is not None and name_node.type == "identifier" else ""
            obj = fn.child_by_field_name("expression") if fn.type == "member_access_expression" else None
            accessor = (SETTER.match(name) and len(argv) == 1) or (GETTER.match(name) and not argv)
            if accessor:
                if obj is not None and obj.type != "this":
                    self.expr(obj)
                    o.t(".")
                if argv:
                    o.t(canon(SETTER.match(name).group(1)), "=")
                    self.expr(argv[0].named_children[-1] if argv[0].type == "argument" and argv[0].named_children else argv[0])
                else:
                    o.t(_member_name(name, 0))
                return
        self.expr(fn)
        self.args(args)


def _member_name(name, argc):
    g = GETTER.match(name)
    if g and argc == 0:
        if g.group(1).lower() == "get":
            return canon(g.group(2))
        return canon(name)
    return canon(name)


PRECEDENCE = {"||": 1, "&&": 2, "|": 3, "^": 4, "&": 5, "==": 6, "!=": 6, "<": 7, ">": 7, "<=": 7,
              ">=": 7, "<<": 8, ">>": 8, ">>>": 8, "+": 9, "-": 9, "*": 10, "/": 10, "%": 10}


def _redundant_parens(paren, inner):
    """Whether "(a op b)" needs no parentheses where it stands, so that "x + (y * z)" and
    "x + y * z" are the same."""
    if inner.type != "binary_expression":
        return False
    op = inner.child_by_field_name("operator")
    prec = PRECEDENCE.get(op.type if op is not None else "")
    if prec is None:
        return False
    parent = paren.parent
    if parent is None:
        return False
    if parent.type == "binary_expression":
        pop = parent.child_by_field_name("operator")
        pprec = PRECEDENCE.get(pop.type if pop is not None else "")
        if pprec is None:
            return False
        if prec > pprec:
            return True
        return prec == pprec and parent.child_by_field_name("left") == paren and prec != 6
    return parent.type in ("argument", "argument_list", "variable_declarator", "return_statement",
                           "expression_statement", "assignment_expression", "arrow_expression_clause",
                           "initializer_expression", "array_initializer", "element_access_expression",
                           "bracketed_argument_list", "array_access")


def _ends_in_jump(n):
    """Whether a statement (or the last of a block) always leaves: return, throw, break, continue."""
    while n is not None and n.type in ("block", "constructor_body"):
        stmts = [c for c in n.named_children if c.type not in COMMENTS]
        n = stmts[-1] if stmts else None
    return n is not None and n.type in ("return_statement", "throw_statement", "break_statement",
                                         "continue_statement", "yield_statement")


def _only_if(n):
    """The if statement that is all of n, when it has no else."""
    while n is not None and n.type == "block":
        stmts = [c for c in n.named_children if c.type not in COMMENTS]
        n = stmts[0] if len(stmts) == 1 else None
    if n is not None and n.type == "if_statement" and n.child_by_field_name("alternative") is None:
        return n
    return None


def _is_statement_rule(switch):
    """A Java arrow switch used as a statement (its rules are statements, not values)."""
    p = switch.parent
    return p is not None and p.type in ("block", "constructor_body", "switch_block_statement_group",
                                        "switch_rule", "expression_statement")


def _arrow_expr(clause):
    inner = [c for c in clause.named_children if c.type not in COMMENTS]
    return inner[0] if inner else None


def _unparen(n):
    while n is not None and n.type == "parenthesized_expression":
        inner = [c for c in n.named_children if c.type not in COMMENTS]
        if len(inner) != 1:
            break
        n = inner[0]
    return n


def _coalesce(c, a, b):
    """For `x == null ? y : x` or `x != null ? x : y`: (x, y), else None."""
    c = _unparen(c)
    if c is None or c.type != "binary_expression":
        return None
    op = c.child_by_field_name("operator")
    left, right = c.child_by_field_name("left"), c.child_by_field_name("right")
    if op is None or left is None or right is None:
        return None
    if right.type != "null_literal":
        if left.type == "null_literal":
            left, right = right, left
        else:
            return None
    x = left.text
    if op.type == "==" and _unparen(b).text == x:
        return left, a
    if op.type == "!=" and _unparen(a).text == x:
        return left, b
    return None


def _string_token(n):
    text = n.text.decode()
    m = re.match(r'^@?"""?(.*?)"?""$', text, re.S) or re.match(r'^@?"(.*)"$', text, re.S)
    body = m.group(1) if m else text
    return '"' + body.replace('""', '"') + '"'


def _number(text):
    t = text.replace("_", "").lower()
    t = re.sub(r"(?<=[0-9a-f.])(ul|lu|l|u|m)$", "", t) if t.startswith("0x") else re.sub(r"(ul|lu|l|u|m|d|f)$", "", t)
    if re.match(r"^\d+\.0$", t):
        t = t[:-2]
    if t.startswith("0x"):
        try:
            return str(int(t, 16))
        except ValueError:
            return t
    return t


def _merge_cases(lines):
    """"case 1:" then "case 2:" with nothing between is "case 1, 2:"."""
    out = []
    for indent, toks in lines:
        if out and out[-1][0] == indent and out[-1][1][:1] == ["case"] and out[-1][1][-1:] == [":"] \
                and toks[:1] == ["case"] and toks[-1:] == [":"]:
            out[-1] = (indent, out[-1][1][:-1] + [","] + toks[1:])
        else:
            out.append((indent, toks))
    return out


def _unalias(toks, alias):
    """"if (x is Foo f) f.bar()" is "if (x is Foo) x.bar()", as in Java before patterns."""
    if not alias:
        return toks
    return [alias.get(t, t) if not (i and toks[i - 1] in (".", "?.")) else t for i, t in enumerate(toks)]


def _tidy(toks):
    """Token-level spellings: "x.count == 0" is "x.isempty", "x.count > 0" "! x.isempty"."""
    out = list(toks)
    i = 0
    while i + 3 < len(out) + 1:
        if out[i:i + 1] == ["count"] and out[i + 1:i + 3] in (["==", "0"], ["<", "1"]):
            out[i:i + 3] = ["isempty"]
        elif out[i:i + 1] == ["count"] and out[i + 1:i + 3] in ([">", "0"], ["!=", "0"], [">=", "1"]):
            # "! a.b.isempty": put the "!" before the receiver
            j = i
            while j >= 2 and out[j - 1] == "." and out[j - 2] not in ("(", ",", "&&", "||", "!", "=", "==", "!=", ")", "]"):
                j -= 2
            out[i:i + 3] = ["isempty"]
            out.insert(j, "!")
            i += 1
        i += 1
    return out


def tokens(lines):
    """The pseudocode as one token list, a line break between statements and an indent mark
    for each level, so that the same tokens in another block don't count as the same."""
    out = []
    for indent, toks in lines:
        out.append("↵" + str(indent))
        out.extend(toks)
    return out


def text(lines):
    return "\n".join("    " * indent + render(toks) for indent, toks in lines)
