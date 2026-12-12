"""Tests of pseudocode.py: Java and the C# the port would write for it lower to the same
pseudocode, and a change in logic doesn't.

    python3 -m unittest tools/port-report/test_pseudocode.py
"""

import os
import sys
import unittest

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import pseudocode as P  # noqa: E402


def java(body, params="Object x"):
    src = f"class A {{\n  Object m({params}) {{\n{body}\n  }}\n}}\n"
    return P.text(P.Source(src, False).body(2, "m"))


def cs(body, params="object x"):
    src = f"class A\n{{\n  object M({params})\n  {{\n{body}\n  }}\n}}\n"
    return P.text(P.Source(src, True).body(3, "M"))


class SameLogic(unittest.TestCase):
    def same(self, j, c, jp="Object x", cp="object x"):
        self.assertEqual(java(j, jp), cs(c, cp))

    def test_implicit_super_calls(self):
        # Java's "super();" and C#'s ": base()" are what both languages do with neither.
        j = P.text(P.Source("class A extends B {\n  A(int c) {\n    super();\n    code = c;\n  }\n}\n", False).body(2, "A"))
        c1 = P.text(P.Source("class A : B\n{\n  A(int c)\n  {\n    Code = c;\n  }\n}\n", True).body(3, "A"))
        c2 = P.text(P.Source("class A : B\n{\n  A(int c)\n    : base()\n  {\n    Code = c;\n  }\n}\n", True).body(3, "A"))
        self.assertEqual(j, c1)
        self.assertEqual(j, c2)
        with_args = P.text(P.Source("class A extends B {\n  A(int c) {\n    super(c);\n  }\n}\n", False).body(2, "A"))
        self.assertIn("super", with_args)

    def test_getters_and_collections(self):
        self.same("return foo.getBar().size();", "return foo.Bar.Count;")
        self.same("return list.get(0).isEmpty();", "return list[0].IsEmpty;")
        self.same("node.setParent(p);", "node.SetParent(p);")
        self.same("node.setParent(p);", "node.Parent = p;")

    def test_declarations_and_loops(self):
        self.same("int n = 0; for (Item i : items) { n += i.getCount(); } return n;",
                  "var n = 0; foreach (var i in items) { n += i.Count; } return n;")

    def test_null_guards_and_coalescing(self):
        self.same("return x == null ? y : x;",
                  "if (x is null) { throw new ArgumentNullException(nameof(x)); } return x ?? y;")
        self.same("if (cache == null) { cache = new HashMap<>(); } return cache;",
                  "return cache ??= new Dictionary<string, int>();")
        self.same("if (x != null && y) { f(); }", "if (x is not null && y) { F(); }")

    def test_switches(self):
        self.same('switch (k) { case 1: case 2: return "a"; default: return "b"; }',
                  'return k switch { 1 or 2 => "a", _ => "b" };', "int k", "int k")

    def test_patterns(self):
        self.same("if (x instanceof Foo) { return ((Foo) x).bar(); } return null;",
                  "if (x is Foo f) { return f.Bar(); } return null;")
        self.same("if (!(x instanceof Foo)) { return null; } return x;",
                  "if (x is not Foo) { return null; } return x;")

    def test_style(self):
        self.same("if (a) { return b; } else { return c; }", "return a ? b : c;")
        self.same("if (a) { if (b) { f(); } }", "if (a && b) { F(); }")
        self.same("return x + (y * z);", "return x + y * z;")
        self.same('String s = "a" + b + "c"; return s;', 'var s = $"a{b}c"; return s;')
        self.same("return Integer.MAX_VALUE;", "return int.MaxValue;")


class DifferentLogic(unittest.TestCase):
    def test_a_changed_constant_shows(self):
        self.assertNotEqual(java("return a + 1;"), cs("return a + 2;"))

    def test_a_dropped_statement_shows(self):
        self.assertNotEqual(java("f(); g();"), cs("F();"))

    def test_precedence_is_kept(self):
        self.assertNotEqual(java("return (x + y) * z;"), cs("return x + y * z;"))


if __name__ == "__main__":
    unittest.main()
