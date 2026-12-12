"""Members of a Java or C# file (types, constructors, methods, properties, fields), and how the
members of a Java file match those of the C# ported from it. Used by port-report.py.

This is a scanner, not a parser: it reads declarations at the top level of each type body,
after comments and string literals are blanked out, which is enough for code in the style of
Saxon and of the port. Method bodies aren't looked into.
"""

import re

TYPE_DECL = re.compile(
    r"(?<![\w.$@])(?:@)?(class|interface|enum|record|struct)\s+([A-Za-z_$][\w$]*)")
JAVA_ANNOTATION = re.compile(r"@(?!interface\b)[\w.]+(?:\s*\((?:[^()]|\([^()]*\))*\))?")
CS_ATTRIBUTE = re.compile(r"^\s*\[(?:[^\[\]]|\[[^\[\]]*\])*\]")
# The name before "(" or "=", with its type parameters: "ListOfOne<T>" in
# "List<T> ListOfOne<T>(", not "List" (the brackets may nest one deep: <Func<T, U>>).
IDENT_BEFORE = re.compile(r"([A-Za-z_$][\w$]*)\s*(?:<(?:[^<>()]|<[^<>()]*>)*>)?\s*$")
OPERATOR = re.compile(r"\boperator\s*([^\s(]+|\w+)\s*$")
MODIFIERS = {
    "public", "private", "protected", "internal", "static", "final", "abstract", "sealed",
    "override", "virtual", "readonly", "const", "volatile", "transient", "synchronized",
    "native", "default", "new", "extern", "unsafe", "partial", "async", "strictfp", "event",
    "required", "implicit", "explicit",
}


class Member:
    __slots__ = ("kind", "name", "params", "line", "start", "scope", "doc")

    def __init__(self, kind, name, params, line, scope):
        self.kind = kind      # type, ctor, method, property, field, init
        self.name = name
        self.params = params  # parameter count, or None
        self.line = line      # 1-based line of the declaration
        self.start = line     # 1-based first line of its doc comment and annotations
        self.scope = scope    # names of the enclosing types, outermost first
        self.doc = ""         # the comment lines above it (raw text)


def _top_level(text, opens="([{<", closes=")]}>"):
    """Yields (index, char, depth) for text, depth counting brackets."""
    depth = 0
    for i, c in enumerate(text):
        if c in opens:
            depth += 1
        elif c in closes:
            depth = max(0, depth - 1)
        yield i, c, depth


def _param_count(header, open_index):
    depth, count, seen = 0, 0, False
    for c in header[open_index + 1:]:
        if c in "(<[{":
            depth += 1
        elif c in ")>]}":
            if depth == 0:
                break
            depth -= 1
        elif c == "," and depth == 0:
            count += 1
        elif not c.isspace():
            seen = True
    return count + 1 if seen else 0


def _primary_ctor_params(header, t):
    """The parameter count of a C# primary constructor after the type name t, or None."""
    rest = header[t.end():]
    k = 0
    while k < len(rest) and rest[k].isspace():
        k += 1
    if k < len(rest) and rest[k] == "<":  # type parameters
        depth = 0
        while k < len(rest):
            if rest[k] == "<":
                depth += 1
            elif rest[k] == ">":
                depth -= 1
                if depth == 0:
                    k += 1
                    break
            k += 1
        while k < len(rest) and rest[k].isspace():
            k += 1
    if k < len(rest) and rest[k] == "(":
        return _param_count(rest, k)
    return None


def _strip_attributes(header, csharp):
    """The header without its leading C# attributes, or without Java's annotations."""
    h = header
    if csharp:
        while True:
            m = CS_ATTRIBUTE.match(h)
            if not m:
                break
            h = h[m.end():]
        return h
    return JAVA_ANNOTATION.sub(" ", h)


def _classify(header, csharp, type_name):
    """Returns (kind, name, params) for a declaration header, or None."""
    h = _strip_attributes(header, csharp)
    h = h.strip()
    if not h:
        return None
    if h in ("static",):
        return ("init", "static {}", None)
    t = TYPE_DECL.search(h)
    if t and "(" not in h[: t.start()] and "=" not in h[: t.start()]:
        return ("type", t.group(2), None)
    # The first "(" and the first "=" at bracket depth 0 tell a method from a field.
    paren = eq = None
    depth = 0
    for i, c in enumerate(h):
        if c in "([{":
            if c == "(" and depth == 0 and paren is None:
                paren = i
            depth += 1
        elif c in ")]}":
            depth = max(0, depth - 1)
        elif c == "=" and depth == 0 and eq is None:
            nxt = h[i + 1] if i + 1 < len(h) else ""
            prev = h[i - 1] if i else ""
            if nxt not in ("=", ">") and prev not in ("=", "!", "<", ">"):
                eq = i
    if paren is not None and (eq is None or paren < eq):
        before = h[:paren]
        if csharp and re.search(r"\bdelegate\b", before):
            m = IDENT_BEFORE.search(before)
            return ("delegate", m.group(1), _param_count(h, paren)) if m else None
        op = OPERATOR.search(before)
        if op:
            return ("method", "operator " + op.group(1), _param_count(h, paren))
        m = IDENT_BEFORE.search(before)
        if not m:
            return None
        name = m.group(1)
        prefix = before[: m.start()]
        while re.search(r"<[^<>]*>", prefix):  # type parameters: "public <T> Foo(...)"
            prefix = re.sub(r"<[^<>]*>", " ", prefix)
        words = [w for w in re.split(r"[\s<>\[\],?]+", prefix) if w]
        is_ctor = name == type_name and not [w for w in words if w not in MODIFIERS]
        if name in ("if", "for", "while", "switch", "catch", "return", "new", "throw"):
            return None
        return ("ctor" if is_ctor else "method", name, _param_count(h, paren))
    end = eq if eq is not None else len(h)
    before = h[:end].rstrip().rstrip(";").rstrip()
    if csharp and before.endswith("]") and re.search(r"\bthis\s*\[", before):
        return ("property", "this[]", None)
    cut = next((i for i, c, d in _top_level(before) if c == "," and d == 0), len(before))
    m = IDENT_BEFORE.search(before[:cut]) if before else None
    if not m:
        return None
    words = [w for w in re.split(r"[\s<>\[\],?]+", before[: m.start()]) if w]
    if not words and not csharp:
        return None  # an enum constant or a bare expression
    return ("field", m.group(1), None)


def scan(code, raw, csharp):
    """Lists the members of a file. code: the text with comments and strings blanked (same
    lines as raw); raw: the original text."""
    if csharp:
        # Preprocessor lines (#pragma, #if, #region) aren't declarations: "#pragma warning
        # restore CA1034, CA1040" would otherwise start the next member's header.
        code = re.sub(r"(?m)^[ \t]*#.*$", "", code)
    members = []
    n = len(code)
    line = 1
    # Stack of frames: ("type", name, is_enum, enum_constants_pending) or ("block",)
    stack = []
    header_chars = []
    header_line = None
    i = 0

    def in_type_body():
        return stack and stack[-1][0] == "type"

    def scope():
        return [f[1] for f in stack if f[0] == "type"]

    def reset():
        nonlocal header_chars, header_line
        header_chars, header_line = [], None

    def skip_block(j):
        """From code[j] == "{", returns the index after the matching "}" and counts lines."""
        nonlocal line
        depth = 0
        while j < n:
            c = code[j]
            if c == "\n":
                line += 1
            elif c == "{":
                depth += 1
            elif c == "}":
                depth -= 1
                if depth == 0:
                    return j + 1
            j += 1
        return n

    def add(kind, name, params, at_line):
        members.append(Member(kind, name, params, at_line, scope()))

    def add_primary_ctor(h, t, at_line):
        """A C# primary constructor, "class Foo(int a) : Base(a)", is the type's constructor."""
        if csharp:
            count = _primary_ctor_params(h, t)
            if count is not None:
                add("ctor", t.group(2), count, at_line)

    # Outside any type (package, imports, namespace): look for type declarations only.
    while i < n:
        c = code[i]
        if c == "\n":
            line += 1
            if header_chars:
                header_chars.append(" ")
            i += 1
            continue
        if not stack or not in_type_body():
            # File level, or a namespace block in C#.
            if c == "{":
                h = "".join(header_chars)
                t = TYPE_DECL.search(h)
                if t:
                    add("type", t.group(2), None, header_line or line)
                    stack.append(("type", t.group(2), t.group(1) == "enum", t.group(1) == "enum"))
                    add_primary_ctor(h, t, header_line or line)
                else:
                    stack.append(("block", None))
                reset()
            elif c == "}":
                if stack:
                    stack.pop()
                reset()
            elif c == ";":
                h = "".join(header_chars)
                t = TYPE_DECL.search(h)
                d = _classify(h, csharp, None) if csharp and "delegate" in h else None
                if d and d[0] == "delegate":
                    add("delegate", d[1], d[2], header_line or line)
                elif t:  # C# "record R(int A);"
                    add("type", t.group(2), None, header_line or line)
                    stack.append(("type", t.group(2), False, False))
                    add_primary_ctor(h, t, header_line or line)
                    stack.pop()
                reset()
            else:
                if not c.isspace() and header_line is None:
                    header_line = line
                header_chars.append(c)
            i += 1
            continue

        frame = stack[-1]
        type_name, is_enum, enum_pending = frame[1], frame[2], frame[3]
        if enum_pending:
            # Enum constants run to the first ";" (or the end of the body).
            if c == ";":
                stack[-1] = ("type", type_name, True, False)
                reset()
                i += 1
            elif c == "}":
                stack.pop()
                reset()
                i += 1
            elif c == "{":
                i = skip_block(i)
            else:
                i += 1
            continue
        if c == "}":
            stack.pop()
            reset()
            i += 1
            continue
        if c == ";":
            h = "".join(header_chars)
            k = _classify(h, csharp, type_name)
            if k:
                add(k[0], k[1], k[2], header_line or line)
            reset()
            i += 1
            continue
        if c == "=" and i + 1 < n and code[i + 1] == ">":
            h = "".join(header_chars)
            k = _classify(h, csharp, type_name)
            if k and k[0] in ("method", "ctor", "field", "property"):
                kind = k[0] if k[0] != "field" else "property"
                # Expression body: on to the ";" at this depth.
                add(kind, k[1], k[2], header_line or line)
                depth = 0
                j = i + 2
                while j < n:
                    cj = code[j]
                    if cj == "\n":
                        line += 1
                    elif cj in "({[":
                        depth += 1
                    elif cj in ")}]":
                        depth -= 1
                    elif cj == ";" and depth <= 0:
                        break
                    j += 1
                i = j + 1
                reset()
                continue
            header_chars.append(c)
            i += 1
            continue
        if c == "{" and "".join(header_chars).count("(") > "".join(header_chars).count(")"):
            # Braces inside parentheses: an annotation's array, @CSharpModifiers(code={"public"}).
            j = skip_block(i)
            header_chars.append(code[i:j].replace("\n", " "))
            i = j
            continue
        if c == "{":
            h = "".join(header_chars)
            k = _classify(h, csharp, type_name)
            if k and k[0] == "type":
                add("type", k[1], None, header_line or line)
                t = TYPE_DECL.search(h)
                stack.append(("type", k[1], t.group(1) == "enum", t.group(1) == "enum"))
                add_primary_ctor(h, t, header_line or line)
                reset()
                i += 1
                continue
            if k and k[0] == "field" and "=" in _strip_attributes(h, csharp):
                # An initializer with braces (array, anonymous class): skip it, go on to ";".
                # Only an "=" outside the attributes counts: a property "{ get; }" under
                # [SuppressMessage(..., Justification = "...")] has no initializer.
                i = skip_block(i)
                header_chars.append(" {} ")
                continue
            if k and k[0] == "field":
                k = ("property", k[1], None)
            if k:
                add(k[0], k[1], k[2], header_line or line)
            elif not h.strip() or h.strip() == "static":
                add("init", "static {}" if h.strip() else "{}", None, header_line or line)
            i = skip_block(i)
            # A C# property may go on with "= value;".
            reset()
            continue
        if not c.isspace() and header_line is None:
            header_line = line
        header_chars.append(c)
        i += 1

    _attach_docs(members, raw.split("\n"))
    return members


def _attach_docs(members, lines):
    """Moves each member's start up over its doc comment, annotations and attributes."""
    taken = 0
    for m in sorted(members, key=lambda m: m.line):
        k = top = m.line - 1  # 0-based; blank lines may sit between a comment and its member
        doc = []
        while k - 1 >= taken:
            s = lines[k - 1].strip()
            if s.startswith(("//", "/*", "*", "@", "[")) or s.endswith("*/"):
                k -= 1
                top = k
                doc.append(s)
            elif not s or s.startswith("#"):  # blank, or a C# preprocessor line
                k -= 1
            else:
                break
        m.start = top + 1
        m.doc = " ".join(reversed(doc))
        taken = m.line


# ---------------------------------------------------------------------------------------------
# Matching


def _norm(name):
    return name.replace("_", "").replace("$", "").lower()


def java_keys(m):
    name = m.name
    keys = [_norm(name)]
    if m.kind == "method":
        g = re.match(r"(get|set|is|has)([A-Z0-9].*)", name)
        if g and (m.params or 0) <= 1:
            keys.append(_norm(g.group(2)))
            if g.group(1) in ("is", "has"):
                keys.append(_norm(name))
            elif g.group(1) == "set":  # setX(v) for a property IsX or HasX
                keys += ["is" + _norm(g.group(2)), "has" + _norm(g.group(2))]
    if m.kind == "type":
        keys.append("i" + _norm(name))
    # The idiom table in ARCHITECTURE.md, "Idiomatic C#": renames that need no note.
    if m.kind == "method":
        if name in IDIOMS:
            keys.append(IDIOMS[name])
        g = re.match(r"iterate([A-Z]\w*)$", name)  # iteratePrefixes() -> Prefixes
        if g and not m.params:
            keys.append(_norm(g.group(1)))
        if m.scope and _norm(name) == _norm(m.scope[-1]):  # Contains.contains() -> DoContains
            keys.append("do" + _norm(name))
    return keys


IDIOMS = {"toString": "tostring", "hashCode": "gethashcode", "equals": "equals",
          "compareTo": "compareto", "iterator": "getenumerator", "close": "dispose",
          "size": "count", "next": "movenext"}


def cs_keys(m):
    keys = [_norm(m.name)]
    if m.kind == "type" and re.match(r"I[A-Z]", m.name):
        keys.append(_norm(m.name[1:]))
    if m.kind == "method" and m.name.endswith("Async"):
        keys.append(_norm(m.name[:-5]))
    return keys


COUNTED = ("type", "ctor", "method")


RENAME_NOTE = re.compile(r"<c>(?:[\w.]*\.)?([a-z]\w*)(?:\([^)]*\))?</c>")


def inherited_renames(files):
    """Renames that overrides inherit: a virtual or abstract C# member whose doc comment names
    the Java member it stands for (Expression.EqualsExpression: "Java's subclasses override
    <c>equals()</c>; here they override this"). Its overrides needn't say so again.

    files: [(raw text, [Member])]. Returns {C# name: {Java names}}.
    """
    renames = {}
    for raw, members in files:
        lines = raw.split("\n")
        for m in members:
            if m.kind not in ("method", "property") or "Java" not in m.doc:
                continue
            decl = " ".join(lines[m.line - 1:m.line + 2]).split("(")[0]
            if not re.search(r"\b(virtual|abstract)\b", decl):
                continue
            for note in RENAME_NOTE.finditer(m.doc):
                if _norm(note.group(1)) != _norm(m.name):
                    renames.setdefault(m.name, set()).add(note.group(1))
    return renames


def match(java, parts, inherited=None):
    """Matches Java members to the members of the C# parts.

    java: [Member]; parts: [(cs path, [Member])]; inherited: inherited_renames(). Returns a
    list as long as java, each entry None or (part index, member index).
    """
    result = [None] * len(java)
    used = set()
    used_by = {}  # C# member -> the Java members matched to it
    index = {}
    for p, (_, members) in enumerate(parts):
        for k, m in enumerate(members):
            for key in cs_keys(m):
                index.setdefault(key, []).append((p, k))

    def cs(ref):
        return parts[ref[0]][1][ref[1]]

    def kind_ok(j, c):
        if j.kind == "type":
            return c.kind in ("type", "delegate")
        if j.kind == "ctor":
            return c.kind == "ctor"
        if j.kind == "field":
            return c.kind in ("field", "property")
        if j.kind == "init":
            return c.kind == "init"
        return c.kind in ("method", "property", "field")

    def same_scope(j, c):
        return bool(j.scope and c.scope) and _norm(j.scope[-1]) in (
            _norm(c.scope[-1]), "i" + _norm(c.scope[-1]), _norm(c.scope[-1])[1:])

    def score(j, c, ref):
        s = 0
        if same_scope(j, c):
            s += 4
        if j.kind == c.kind or (j.kind == "method" and c.kind == "property"):
            s += 2
        if j.params is not None and c.params is not None and j.params == c.params:
            s += 2
        if _norm(j.name) == _norm(c.name):
            s += 3  # hasNext() is the property HasNext before it's the method Next()
        if ref in used:
            s -= 6  # a getter and setter may share a property; prefer a fresh member
        return s

    # Pass 0 takes only members of the same enclosing type, so that a Java member whose type the
    # C# lacks can't take another type's member first; pass 1 takes any unused member; pass 2
    # lets merged overloads share one. Constructors match in order of declaration, per type.
    for phase in (0, 1, 2):
        for i, j in enumerate(java):
            if result[i] is not None or j.kind == "init":
                continue
            best, best_score = None, None
            for key in java_keys(j):
                for ref in index.get(key, ()):
                    c = cs(ref)
                    if not kind_ok(j, c):
                        continue
                    if phase == 0 and j.scope and c.scope and not same_scope(j, c):
                        continue
                    if ref in used and not (j.kind == "method" and c.kind == "property"):
                        # A C# member already matched stands for another Java member only as
                        # merged overloads (optional parameters): same type, other arity.
                        if phase < 2 or any(java[u].params == j.params or java[u].scope != j.scope
                                             for u in used_by[ref]):
                            continue
                    s = score(j, c, ref)
                    if best_score is None or s > best_score:
                        best, best_score = ref, s
            if j.kind == "ctor" and best is None:
                for p, (_, members) in enumerate(parts):
                    for k, c in enumerate(members):
                        if c.kind == "ctor" and (p, k) not in used and (not c.scope or not j.scope or _norm(c.scope[-1]) == _norm(j.scope[-1])):
                            if c.params == j.params:
                                best = (p, k)
                                break
                    if best:
                        break
            if best is not None:
                result[i] = best
                used.add(best)
                used_by.setdefault(best, []).append(i)

    # A Java constructor with no parameters, where the C# type declares no constructor: C#'s
    # implicit one, or a static class (a Java class with only a private constructor).
    declares_ctor = {_norm(c.scope[-1]) for _, members in parts for c in members
                     if c.kind == "ctor" and c.scope}
    for i, j in enumerate(java):
        if result[i] is not None or j.kind != "ctor" or j.params or not j.scope:
            continue
        for p, (_, members) in enumerate(parts):
            for k, c in enumerate(members):
                if c.kind == "type" and _norm(c.name) == _norm(j.scope[-1]) \
                        and _norm(c.name) not in declares_ctor:
                    result[i] = (p, k)
                    break
            if result[i] is not None:
                break

    # A Java interface the port made a delegate: its methods are the delegate's Invoke.
    for i, j in enumerate(java):
        if result[i] is not None or j.kind != "method" or not j.scope:
            continue
        for t, ref in enumerate(result):
            if ref and java[t].kind == "type" and java[t].name == j.scope[-1] \
                    and parts[ref[0]][1][ref[1]].kind == "delegate":
                result[i] = ref
                break

    # Renames the C# documents: "(Java <c>oldName</c>)" in a member's doc comment.
    for i, j in enumerate(java):
        if result[i] is not None or j.kind not in COUNTED:
            continue
        pat = re.compile(r"<c>(?:[\w.]*\.)?" + re.escape(j.name) + r"\b")
        for p, (_, members) in enumerate(parts):
            for k, c in enumerate(members):
                # A property can stand for both a getter and a setter (or a set of them).
                if ((p, k) in used and not (j.kind == "method" and c.kind == "property")) \
                        or "Java" not in c.doc:
                    continue
                if pat.search(c.doc):
                    result[i] = (p, k)
                    used.add((p, k))
                    break
            if result[i] is not None:
                break

    # Overrides of a member whose doc comment documents the rename (inherited_renames).
    for i, j in enumerate(java):
        if result[i] is not None or j.kind != "method" or not inherited:
            continue
        for p, (_, members) in enumerate(parts):
            for k, c in enumerate(members):
                if (p, k) in used or c.kind not in ("method", "property") \
                        or j.name not in inherited.get(c.name, ()):
                    continue
                if (j.scope and c.scope and not same_scope(j, c)) or \
                        (c.kind == "method" and c.params != j.params):
                    continue
                result[i] = (p, k)
                used.add((p, k))
                break
            if result[i] is not None:
                break
    return result
