"""What the port leaves out on purpose, or hasn't ported yet: the notes the C# writes about Java
members it doesn't have, and the registry of whole Java files (not-ported.json). Used by
port-report.py. See tools/port-report/README.md, "Left out".

A note in a C# doc comment, usually on the type, names the Java members:

    /// Not ported: <c>exportAttributes</c>, <c>getStreamerName</c> (SEF export and streaming:
    /// ARCHITECTURE.md).
    /// Not ported yet: <c>parseStringTemplate</c> (XPath 4.0 string templates).
    /// (Java override not needed: <c>getImplementationMethod</c>, the base class's is the same.)

The note runs from the colon to the end of its sentence (a full stop at the top level of the
brackets) or of its paragraph, so one note can name several members. A note that ends with its
colon and goes on in a list (<list>...</list>) takes the whole list. Each <c>name</c> is a Java
member, or Class.member, with or without its parameters; members of that name the C# doesn't
match take the note's state:

- "Not ported:" and "Java override not needed:" are "left out": deliberate, so the member stops
  counting as a gap;
- "Not ported yet:" is "not ported yet": still to do, so it still counts, but it's written down.
"""

import json
import os
import re

LEFT, PENDING = "L", "Y"

# "Not ported:", "Not ported yet:", "Not ported yet, with what they wait for:", and "Java
# override(s) not needed:". The capital N keeps "(not ported yet)" in running text out.
NOTE = re.compile(
    r"(?:\bNot ported(?P<yet> yet)?\b[^:.<>]{0,60}|\bJava overrides? not needed\b):")
CODE = re.compile(r"<c>(.*?)</c>", re.S)
PARAGRAPH_END = re.compile(r"</(?:para|remarks|summary|returns|item)>|<para>")
NAME = re.compile(r"^(?:[A-Za-z_$][\w$]*\.)*[A-Za-z_$][\w$]*$")


def _plain(doc):
    """A doc comment's text without its comment markers, on one line."""
    text = re.sub(r"(?m)^\s*(?:///?|/\*\*?|\*/?)", " ", doc)
    text = re.sub(r"\s(?:///?|\*)(?=\s)", " ", text)  # markers inside a joined comment
    return re.sub(r"\s+", " ", text)


def _note_text(text, start):
    """The text of the note that starts at text[start] (just after its colon)."""
    rest = text[start:]
    stripped = rest.lstrip()
    if stripped.startswith("</para>") or stripped.startswith("<list"):
        lst = re.search(r"<list\b.*?</list>", rest, re.S)
        if lst:
            return rest[: lst.end()]
    depth = 0
    i, n = 0, len(rest)
    while i < n:
        c = rest[i]
        if c == "<":
            if rest.startswith("<c>", i):  # code: no sentence ends inside it
                j = rest.find("</c>", i)
                i = n if j < 0 else j + 4
                continue
            if PARAGRAPH_END.match(rest, i):
                return rest[:i]
        elif c in "([":
            depth += 1
        elif c in ")]":
            depth = max(0, depth - 1)
        elif c == "." and depth == 0 and (i + 1 == n or rest[i + 1].isspace()):
            return rest[:i]
        i += 1
    return rest


def parse(doc):
    """The notes in a doc comment: [(state, [(qualifier or None, name)], text)]."""
    if not doc or "ot ported" not in doc and "not needed" not in doc:
        return []
    text = _plain(doc)
    notes = []
    for m in NOTE.finditer(text):
        body = _note_text(text, m.end())
        names = []
        for code in CODE.finditer(body):
            ref = re.sub(r"\(.*", "", code.group(1)).strip()
            if not NAME.match(ref):
                continue
            qualifier, _, name = ref.rpartition(".")
            names.append((qualifier.rsplit(".", 1)[-1] or None, name))
        state = PENDING if m.group("yet") else LEFT
        summary = re.sub(r"<[^>]+>", "", m.group(0) + body).strip()
        notes.append((state, names, summary[:300]))
    return notes


def file_notes(members):
    """{name: [(state, qualifier, text)]} from every doc comment of a C# file's members."""
    out = {}
    for m in members:
        for state, names, text in parse(m.doc):
            for qualifier, name in names:
                out.setdefault(name, []).append((state, qualifier, text))
    return out


def member_state(java_member, notes):
    """The (state, text) a C# file's notes give an unmatched Java member, or None. A note with
    a qualifier (Class.member) is for that enclosing type (or the type itself)."""
    for state, qualifier, text in notes.get(java_member.name, ()):
        if qualifier is None or qualifier in java_member.scope[-1:] or \
                qualifier == java_member.name:
            return state, text
    return None


# ---------------------------------------------------------------------------------------------
# Whole Java files: not-ported.json


REGISTRY = os.path.join(os.path.dirname(os.path.abspath(__file__)), "not-ported.json")


# The kinds of left-out file in not-ported.json, and the report status each one gets.
KINDS = {
    "platform": "left-platform",     # Java platform code: a Java idiom or API .NET has its own of
    "jaxp": "jaxp",                  # JAXP, SAX and StAX: Java's XML APIs
    "pe-ee": "beyond-he",            # needs Saxon-PE or Saxon-EE
    "superseded": "left-superseded", # superseded in Saxon itself
    "replaced": "java-replaced",     # done another way in the port (an interface folded in)
    "unused": "java-unused",         # nothing in Saxon-HE uses it
}


def load_registry(path=REGISTRY, older=False):
    """{java path or package ending "/": (state, reason, status)} from not-ported.json. The
    status is the report's: KINDS[kind] for a file left out, None for one still to port. With
    older (an earlier commit's file, for --check), a plain string, the form before kinds, is a
    file left out and counted as unused."""
    if not os.path.exists(path):
        return {}
    with open(path, encoding="utf-8") as f:
        data = json.load(f)
    out = {}
    for key, value in data.items():
        if key.startswith("$"):
            continue
        if older and isinstance(value, str):
            out[key] = (LEFT, value, KINDS["unused"])
        elif value.get("yet"):
            out[key] = (PENDING, value["reason"], None)
        else:
            if value.get("kind") not in KINDS:
                raise ValueError(f"not-ported.json: {key} needs a kind, one of {', '.join(KINDS)}")
            out[key] = (LEFT, value["reason"], KINDS[value["kind"]])
    return out


def registered(java, registry):
    """The (state, reason) the registry gives a Java file, by its own path or its package's."""
    if java in registry:
        return registry[java]
    best = None
    for key, value in registry.items():
        if key.endswith("/") and java.startswith(key) and (best is None or len(key) > len(best[0])):
            best = (key, value)
    return best[1] if best else None
