"""Tests of not_ported.py: python3 -m unittest tools/port-report/test_not_ported.py"""

import os
import sys
import unittest

sys.dont_write_bytecode = True
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import not_ported  # noqa: E402
from not_ported import LEFT, PENDING  # noqa: E402


def doc(*lines):
    """A doc comment as members.py attaches it: its lines stripped and joined."""
    return " ".join("/// " + line for line in lines)


class ParseTest(unittest.TestCase):
    def names(self, text):
        return [(state, [n for _, n in names]) for state, names, _ in not_ported.parse(text)]

    def test_sentence(self):
        self.assertEqual(self.names(doc(
            "<summary>A function.</summary>",
            "<remarks>Not ported: <c>exportAttributes</c>, <c>getStreamerName</c> (SEF export and",
            "streaming: ARCHITECTURE.md). The rest is <c>notANote</c>.</remarks>")),
            [(LEFT, ["exportAttributes", "getStreamerName"])])

    def test_yet_and_qualified_names_with_parameters(self):
        found = not_ported.parse(doc(
            "Not ported yet: <c>Foo.bar(int)</c> and <c>baz()</c>; <c>java.util.regex</c> isn't",
            "a member. Next sentence <c>other</c>."))
        self.assertEqual(found[0][0], PENDING)
        self.assertEqual(found[0][1], [("Foo", "bar"), (None, "baz"), ("util", "regex")])

    def test_paragraph_end(self):
        self.assertEqual(self.names(doc(
            "<para>Not ported: <c>a</c> and <c>b</c></para>", "<para><c>c</c> is.</para>")),
            [(LEFT, ["a", "b"])])

    def test_list(self):
        self.assertEqual(self.names(doc(
            "<para>Ported so far: some. Not ported yet, with what they wait for:</para>",
            "<list type=\"bullet\">",
            "<item><c>getNumberAny</c>, for <c>xsl:number</c>;</item>",
            "<item><c>copy</c> to an <c>Outputter</c>.</item>",
            "</list>",
            "<para>Then <c>notThis</c>.</para>")),
            [(PENDING, ["getNumberAny", "copy", "Outputter"])])

    def test_override_not_needed(self):
        self.assertEqual(self.names(doc(
            "(Java override not needed: <c>getImplementationMethod</c>, the base class's is the",
            "same.)")),
            [(LEFT, ["getImplementationMethod"])])

    def test_running_text_isnt_a_note(self):
        self.assertEqual(self.names(doc(
            "The Java writes through a <c>ComplexContentOutputter</c> (not ported yet) to it.")), [])
        self.assertEqual(self.names(doc("Not ported: the streamer name.")), [(LEFT, [])])


class StateTest(unittest.TestCase):
    class M:
        def __init__(self, name, scope):
            self.name, self.scope = name, scope

    def test_qualifier(self):
        notes = not_ported.file_notes([type("D", (), {"doc": doc(
            "Not ported: <c>Inner.run</c>, <c>close</c>.")})()])
        self.assertEqual(not_ported.member_state(self.M("run", ["Outer", "Inner"]), notes)[0], LEFT)
        self.assertIsNone(not_ported.member_state(self.M("run", ["Outer"]), notes))
        self.assertEqual(not_ported.member_state(self.M("close", ["Outer"]), notes)[0], LEFT)


class RegistryTest(unittest.TestCase):
    def test_package_and_file(self):
        registry = {"a/b/": (LEFT, "package"), "a/b/C.java": (PENDING, "file"),
                    "a/b/d/": (LEFT, "inner")}
        self.assertEqual(not_ported.registered("a/b/C.java", registry), (PENDING, "file"))
        self.assertEqual(not_ported.registered("a/b/D.java", registry), (LEFT, "package"))
        self.assertEqual(not_ported.registered("a/b/d/E.java", registry), (LEFT, "inner"))
        self.assertIsNone(not_ported.registered("a/x/E.java", registry))

    def test_the_registry_loads(self):
        registry = not_ported.load_registry()
        self.assertTrue(all(state in (LEFT, PENDING) and why for state, why, _ in registry.values()))
        # Every file left out says what kind of file it is, which sets its status.
        self.assertTrue(all(status in not_ported.KINDS.values()
                            for state, _, status in registry.values() if state == LEFT))

    def test_a_left_out_file_needs_a_kind(self):
        import json, os, tempfile
        with tempfile.TemporaryDirectory() as tmp:
            path = os.path.join(tmp, "np.json")
            with open(path, "w", encoding="utf-8") as f:
                json.dump({"a/B.java": {"reason": "why"}}, f)
            with self.assertRaises(ValueError):
                not_ported.load_registry(path)
            with open(path, "w", encoding="utf-8") as f:
                json.dump({"a/B.java": {"kind": "unused", "reason": "why"},
                           "a/C.java": {"reason": "later", "yet": True}}, f)
            self.assertEqual(not_ported.load_registry(path),
                             {"a/B.java": (LEFT, "why", "java-unused"), "a/C.java": (PENDING, "later", None)})


if __name__ == "__main__":
    unittest.main()
