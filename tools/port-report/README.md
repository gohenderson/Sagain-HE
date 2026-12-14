# Port report

`port-report.py` builds one HTML page that puts every Java file of Saxon-HE beside the C# it was
ported to: line counts, the difference between them, how many types each declares, a
side-by-side compare, and notes on how closely the C# keeps the Java's behaviour.

```sh
python3 tools/port-report/port-report.py          # writes artifacts/port-report.html
python3 tools/port-report/port-report.py --json artifacts/port-report.json   # the rows as JSON too
```

The latest is published at https://gohenderson.github.io/Sagain-HE/ by the Port report
workflow (`.github/workflows/port-report.yml`) whenever `main` changes `src/`, `java/src/` or this
folder.

Python 3.8 or later, standard library only. It reads the files git tracks, so it takes a few
seconds and needs no build. `artifacts/` is git-ignored: the page is regenerated, not committed.
Options: `--out`, `--json`, `--notes`, `--ref` (the branch the compare links read, `main` by
default) and `--repo` (`owner/name`, from the `origin` remote by default).

## How files are matched

Every C# file under `src/` starts with `// Ported from <java path> (Saxon-HE 13.1).` or
`// New in the port: …` (ARCHITECTURE.md, "Traceability"). That header is the whole mapping;
nothing is guessed from file names, because the port renames (`Receiver.java` →
`IReceiver.cs`), splits (`Configuration.java` → `Configuration.cs` and
`ConfigurationFeatures.cs`) and merges (`Saplings.java and package-info.java`).

Every file gets one status. The page shows them as tiles in four groups.

| Group | Status | Meaning |
|---|---|---|
| The port | Ported | A C# header names the Java file. Several C# files can name one Java file: they're listed together and their lines summed. |
| | Ported in part | Every C# file that names it says `(in part)` or similar. |
| Not ported yet | Missing feature | A feature the port doesn't have yet (`MISSING`), each one in ARCHITECTURE.md. None is left. |
| | Optimization | An optimization the port leaves out (`OPTIMIZATIONS`). None is left. |
| Not needed in an HE port on .NET | Needs Saxon-PE/EE | Only Saxon-PE or Saxon-EE uses it (`NEEDS_PE_EE`, or kind `pe-ee` in `not-ported.json`): XPath, XSLT and XQuery 4.0 (which need PE), XQuery Update, streaming, schema validation, the EE optimizer, SEF export and PE's extensions. |
| | JAXP (Java XML API) | Saxon's implementation of JAXP, the Java API for XML Processing (`JAXP_REASONS`, or kind `jaxp`): its transformer and XPath APIs, SAX, StAX, DOM and datatypes, and the classes that carry them through Saxon. .NET has no such API to implement. |
| | Java platform code | Java's own platform APIs and idioms that .NET has its own of (`JAVA_PLATFORM`, or kind `platform`): Java iterables and int iterators, `java.util.regex`, Java double formatting, functional interfaces (delegates in .NET), checked-exception helpers, class loading, `java.util.logging` and the like. |
| | Java XML library adapters | `option.axiom`, `jdom2`, `xom`, `dom4j` (`NOT_PORTED_PACKAGES`). |
| | Saxonica's transpiler hints | `net.sf.saxon.transpile`, read as hints, not ported. |
| | Superseded in Saxon | Kept in Saxon for old code, with a newer way the port has (kind `superseded`): `OutputURIResolver` (now `ResultDocumentResolver`), the old `MessageListener`s, the debugger hook. |
| | Done another way in the port | An interface folded into the classes that use it (kind `replaced`), or any other unported file that ported Java code refers to (the reason then names the Java files that use it). |
| | Unused in Saxon-HE | Nothing in Saxon-HE uses it (kind `unused`: diagnostic filters, development counters, classes only Saxon-PE's extensions use), or no Java file refers to it, or only unported ones do. |
| | Package documentation | `package-info.java`: no code. |
| New in C#: no Java file | SaxonCS's API, Stands in for Java's library, .NET XML bridges, Other | `// New in the port`, sorted by what the header says the file is. |

The tiles of the first two groups are shown at first; the rest are hidden, so the shares are of
what an HE port on .NET needs. "Who refers to it" is found by the file's simple name in the
other Java files' code (comments and strings taken out), so it's a good guide, not a proof.

The script warns when a header names a Java file `java/` doesn't have.

## The numbers

- **Lines**: by default the lines left after blank lines and comments are taken out ("Count:
  Code lines"), or every line of the file ("All lines"). Code lines are the default because
  Saxon's Javadoc is often longer than the port's XML documentation, which made nearly every
  file look much shorter in C#.
- **% diff**: (C# lines − Java lines) / Java lines. Its color in the chart goes from green (0%)
  through amber to red (100% or more); a Java file not ported yet is dark red, and
  any other status takes its tile's colour. Sorting by it sorts by size, ignoring the sign, with
  a missing side as the largest.
- **Members**: how many of the Java file's types, constructors and methods have a C#
  counterpart (below), as "matched/total", sorting and filtering by the percentage. The chart
  can show this instead of the line difference ("Chart: Member coverage").
- **Classes**: type declarations, nested ones included, outside comments and strings: Java's
  `class`, `interface`, `enum`, `record`; C#'s `class`, `interface`, `enum`, `struct`,
  `record`, `delegate`. Anonymous classes aren't counted.

## The page

- Click a column header to sort by it (again to reverse); shift-click to add it as the next
  sort key. The chart is drawn in the table's order, first row on the left. By default every bar
  is full height, so the color alone shows the difference ("Bars: Height shows it" makes taller
  bars worse, as before), and each bar is as wide as its file's share of the Java lines ("Width:
  Per file" makes them all as wide). So the chart's colors are in proportion to how much of
  Saxon is in each state, not how many files.
- **Java bug markers.** A circle on a file's bar marks each Java bug the port doesn't keep, from
  the summary table in SAXON-BUGS.md (`java_bugs` in the script). The bar stands for the whole
  Java file, top to bottom, so the circle is as far down as the bug's member is in the file (its
  declaration line over the file's lines; the type's line when the table names no member).
  Hover over a circle, or tap it on a touch screen, for the bug's number, what goes wrong and the
  line. The Status column lists a file's bugs ("Java bug fixed: #1"), so its filter finds them.
  The script warns when the table names a file `java/` doesn't have.
  Each bug has a type, from `bug-types.json` (by its number in SAXON-BUGS.md): wrong result,
  unexpected exception, wrong or lost error, stale state or cache, corrupts data or a tree,
  XPath 4.0 rules in 3.1, performance or noise. The buttons under the chart show or hide the
  markers of each type ("All", "None"); the tooltip and the Status column give the type. A new
  bug in SAXON-BUGS.md needs a type there too: until it has one it's "Untyped", and the script
  warns.
- Filters, which narrow the chart as well as the table:
  - a box under each column header. Number columns take comparisons: `>50`, `<=10`, `=0`,
    `!=1`, a range `10-50`, and commas for "any of" (`<5, >200`). The % diff filter compares
    the size of the difference, as its sort does, and a row missing a side counts as larger
    than any number (or type `no C#` / `no Java`). Text columns take words that must all
    appear, `!word` for one that mustn't, and `(empty)` / `!(empty)` (for example, notes not
    written yet);
  - the search box, which matches paths, statuses and notes in any column;
  - the tiles at the top, which show or hide each status. Each tile also gives its share of the
    Java lines shown, so a hidden status is left out of the whole. Only "The port" and "Not
    ported yet" start shown: the shares are then of what a Saxon-HE port on .NET needs.
  "Clear filters" resets them all (and hides the set-aside groups again).
- **Compare** opens both files side by side, read from GitHub (raw.githubusercontent.com) at
  the commit the report was built from, or `main` if that commit isn't on GitHub. "Aligned by
  member" pads the two files so each matched member starts on the same row, the way a source
  map lines up generated code with its source: green is matched, amber matched but out of
  order (click to jump to it), red a Java member with no C# match, blue a C# member with no
  Java one. The outline on the left lists the Java members; click one to go to it. "Plain"
  shows the files as they are.

## Links to a view

A link can open the page on a particular view, with these query parameters (read once, when
the page loads):

| Parameter | Value | Same as |
| --- | --- | --- |
| `chart` | `diff` or `members` | Chart: Line diff, Member coverage |
| `count` | `code` or `lines` | Count: Code lines, All lines |
| `bars` | `flat` or `tall` | Bars: Same height, Height shows it |
| `width` | `lines` or `files` | Width: By Java lines, Per file |
| `q` | text | the search box |
| `sort` | column ids, comma-separated; `-` before one for descending (`-jlines`) | clicking the headers |
| `show` | status keys, comma-separated (`ported`, `jaxp`, `beyond-he`, ... as in `STATUS` in `template.html`), or `all` | the tiles: only these statuses shown |
| `bugs` | bug types, comma-separated (`wrong`, `crash`, ... as in `bug-types.json`), or `all` | the bug-marker buttons: only these shown |
| a column id (`java`, `cs`, `members`, `logic`, `status`, `note`, ...) | a filter | the box under that column |

For example, `?chart=members&width=files` shows member coverage with one bar per file, and
`?status=bug&sort=-jlines` lists the files where the port fixes a Java bug, largest first. The
Compare links (`#compare?java=…&cs=…`, with `&view=logic` for the Logic mode) work with these
or alone. README.md links to a few views.

## How members are matched

`members.py` lists each file's members: the declarations at the top level of every type body
(nested types too), after comments and strings are blanked, with method bodies skipped. Java
members are then matched to the C# members of the files ported from them, by the port's
naming rules (ARCHITECTURE.md, "Idiomatic C#"):

- names compare ignoring case and underscores (`getFoo` → `GetFoo`, `foo` → `_foo`,
  `MAX_VALUE` → `MaxValue`);
- `getX()`, `setX(v)`, `isX()` and `hasX()` also match a property `X` (or `IsX`, `HasX`);
- a type `Foo` also matches `IFoo`, and a Java interface the port made a delegate matches the
  delegate (with its method);
- `toString`, `hashCode`, `iterator` and `close` match `ToString`, `GetHashCode`,
  `GetEnumerator` and `Dispose`;
- among several candidates, the one in the same enclosing type, of the same kind and with the
  same number of parameters wins, and a member of the same name beats a property made from a
  getter (`hasNext()` is `HasNext` before it's `Next()`); members of the same enclosing type
  are matched first, so a Java type the C# lacks can't take another type's members;
- constructors pair up by parameter count; a C# primary constructor (`class Sink(PipelineConfiguration
  pipe)`) is a constructor, and a Java constructor with no parameters matches the type when the
  C# type declares none (C#'s implicit constructor, or a static class);
- one C# member stands for several Java members only as a property for a getter and setter, or
  as overloads merged into one with optional parameters (same type, different parameter counts);
- a member whose doc comment names a Java member, as `(Java <c>oldName</c>)`, is matched to it
  (renames, which ARCHITECTURE.md asks to be documented that way; a property's comment can name
  its getter and its setter, `(Java <c>getX</c>, <c>setX</c>)`), and so are the overrides of
  a virtual or abstract member whose doc comment names one (`Expression.EqualsExpression`,
  "Java's subclasses override `<c>equals()</c>`"): the overrides needn't say it again.

What it can't see: a member split into several, or merged, or moved to another C# file the
header doesn't name. Those show as unmatched, so a low percentage is a place to look, not
proof of a gap.

## Left out

What the port leaves out on purpose is written down in one fixed form, which the report reads
(`not_ported.py`), so a deliberate omission stops counting as a gap and what's left is the real
to-do list.

**Members of a ported file.** A doc comment in the C# file, usually on the type, names them:

```csharp
/// Not ported: <c>exportAttributes</c>, <c>getStreamerName</c> (SEF export and streaming:
/// ARCHITECTURE.md).
/// Not ported yet: <c>parseStringTemplate</c> (XPath 4.0 string templates).
/// (Java override not needed: <c>getImplementationMethod</c>, the base class's does the same.)
```

- `Not ported:` and `Java override not needed:` mean left out on purpose. Those members don't
  count: Members shows "matched/counted", with "+N" for the N left out, and the percentage is
  of the rest.
- `Not ported yet:` means still to do. They still count as gaps, but they're written down.
- The note runs from its colon to the end of its sentence (a full stop outside brackets) or of
  its paragraph, so one note can name several members, each in `<c>…</c>`: `name`,
  `name(args)` or `Class.name` (for a member of that nested class). A note whose colon ends its
  `<para>` takes the `<list>` after it. Only members the matcher didn't match take a note's state,
  so naming one that is matched does nothing.
- Compare shows a left-out member in grey and one not ported yet hatched red; hover for the
  note. The outline's count leaves out the left-out members too.

**Whole Java files.** `not-ported.json` lists Java files (or packages, ending `/`) that no C#
header names, with the reason and its kind, `{"kind": "…", "reason": "…"}`, or
`{"reason": "…", "yet": true}` for one still to port ("Missing feature"). The kind sets the
file's status: `platform` (Java platform code), `jaxp` (JAXP), `pe-ee` (Needs Saxon-PE/EE),
`superseded` (Superseded in Saxon), `replaced` (Done another way in the port) or `unused`
(Unused in Saxon-HE); a file without one is an error, so nothing lands in a vague "left out".
The script warns when an entry names a file `java/` doesn't have, or one a C# header says is
ported. The tables at the
top of `port-report.py` (`MISSING`, `NEEDS_PE_EE`, `JAVA_PLATFORM` and the rest) do the same job
for whole groups of files and stay where they are.

**Headers name every Java file a C# file absorbs**, nested classes folded into an existing class
included, with the nested class in brackets, so the matcher can find their members:

```csharp
// Ported from net/sf/saxon/expr/instruct/BlockIterator.java and
// net/sf/saxon/expr/instruct/Block.java (BlockElaborator.BlockIterator) (Saxon-HE 13.1).
```

## The check on pull requests

```sh
python3 tools/port-report/port-report.py --check origin/main
```

builds the report twice, at `HEAD` and at its merge base with `origin/main` (in a temporary git
worktree, with this checkout's scripts, so a change to the scripts moves both sides alike), and
compares the Java files the branch touches: a Java file it changes, or one a changed C# file is
ported from (by the header before or after). For each one:

- **error** if its matched-member count goes down;
- **error** if a Java type, constructor or method becomes unmatched (or is new and unmatched)
  without a note: `Not ported:`, `Not ported yet:` or `Java override not needed:` ("Left out");
- **warning** if a Java method marked `@Override` is newly unmatched, noted or not: the C# then
  gets the base class's behaviour.

The Port report check workflow (`.github/workflows/port-report-check.yml`) runs it, with the
report scripts' tests, on every pull request that changes `src/`, `java/src/` or this folder. The
errors and warnings are annotations on the Java lines, and the job summary has a table of each
touched file's matched members before and after. So member coverage can only go up: port the
member, or say why not. When a drop is right (the matcher used to count a wrong match), say so in
the pull request.

## Notes

`notes.json` holds the Notes column, keyed by the Java path relative to `java/src/main/java`
(`net/sf/saxon/Foo.java`), or by the C# path (`src/Saxon/Api/Feature.cs`) for a C#-only row.
A value is the note, or an object with a `note` field and whatever else is useful (the commit it
was written against, say). The script only reads this file, so regenerating the page never loses
a note; a note whose key matches no row is kept, and the script and page say so. The `--json`
output lists every row with its key, which is what a pass that writes notes works from.

## Logic diff

The members match says whether a member has a C# counterpart, not whether its body does the
same thing. `logic-diff.py` compares that: it lowers each matched Java method and its C# to one
pseudocode (`pseudocode.py`) and diffs the two.

```sh
pip install -r tools/port-report/requirements-logic.txt        # tree-sitter, for this only
python3 tools/port-report/port-report.py --json artifacts/port-report.json
python3 tools/port-report/logic-diff.py artifacts/port-report.json --pages artifacts/site
python3 tools/port-report/port-report.py --logic artifacts/logic-summary.json --out artifacts/site/index.html
python3 -m unittest tools/port-report/test_pseudocode.py
```

It reads the member matching from the report's JSON, so it compares the pairs the report shows
(methods, constructors, and Java getters and setters matched to C# properties). All 1,417
ported files take about 80 seconds (`--files 'functions/*'` for fewer). It writes:

- `artifacts/logic-summary.json`: each Java file's score and review counts, which
  `port-report.py --logic` puts in the report's **Logic** column;
- with `--pages DIR`, `DIR/logic/<java path>.json`: each matched method's two pseudocodes, lined
  up, which Compare's **Logic** mode reads from beside the page (so open the page from a web
  server, `python3 -m http.server -d artifacts/site`, not as a file);
- `artifacts/logic-diff.json` (every pair, with both pseudocodes and their diff) and
  `artifacts/logic-diff.md` (the spread of scores, every file by score, and the 40 lowest members
  with their diffs), for reading outside the page.

The Port report workflow builds all of this and publishes the `logic/` files with the page.
The pseudocode isn't committed: like the page, it's rebuilt from the source.

### Reviewing a difference

The Logic column gives the file's score (its methods' similarity, weighted by size) and how
many of its differing methods nobody has reviewed: "3 to review" links to the Logic mode, where
the outline marks each method (red: to review, amber: reviewed, green: the same). Filter the
column with `to review` to list them all.

A reviewed difference is recorded in `logic-reviewed.json`, with a hash of the two pseudocodes
and the reason:

```sh
python3 tools/port-report/logic-diff.py artifacts/port-report.json \
    --review functions/Subsequence_3.java Subsequence_3.subSequence --why "SAXON-BUGS.md 26"
```

(`--review FILE` with no member records every differing method of the file.) While the two
pseudocodes stay the same, the method counts as reviewed; when either side changes (the port is
edited, or Saxon's Java is updated), its hash no longer matches and it's to review again. Read
the diff before recording it: most differences are the port's rewrites, but some are bugs, a
Java bug the port fixes (which belongs in SAXON-BUGS.md) or a gap in the port.

The pseudocode keeps the logic and drops what the port's rules change on purpose:

- types, modifiers, annotations, attributes, casts, generic arguments, `this.`, and where a
  variable is declared (`Foo x = …`, `var x = …` and `x = …` are all `x = …`);
- names as the matcher compares them: case and underscores, `getX()` and `GetX()` as the
  property `x`, `setX(v)` as `x = v`, `size()`, `length()` and `.Length` as `count`, `IFoo` as
  `foo`, Java's library types and exceptions as .NET's, namespaces (`Om.NamespaceUri` is
  `NamespaceUri`), `a.equals(b)` as `a == b`, `list.get(i)` and `s.charAt(i)` as `x[i]`;
- renames the matcher found (a Java method matched to a C# member of another name is renamed at
  its calls; a Java type matched to another name, `Type` to `SaxonType`, likewise), parameter
  names by position, and a pattern's variable (`x is Foo f`) as the variable it tests;
- one spelling for constructs both languages have: loops (`for x in xs`), `if`/`else` (an
  `else` after a `return` is dropped, `if (a) { if (b) … }` is `if a && b`), ternaries
  (`return c ? a : b` is `if c return a; return b`), switches (C#'s switch expressions are
  switch statements, `case 1: case 2:` is `case 1, 2:`, the closing `break` goes), `??` and
  `??=` as the null checks Java writes, `is null` and `is not T`, string interpolation as
  concatenation, redundant parentheses, `lock`/`synchronized`, `using`/try-with-resources,
  lambdas and method references, and a Java interface's call (`f.eval(x)`) where the port made
  it a delegate (`f(x)`);
- the C#'s CA1062 null guards (`ArgumentNullException`), `GC.SuppressFinalize`, and asserts.

The similarity is difflib's ratio over the two pseudocodes' tokens (0-100). It measures how
far the C# was restructured, not whether it behaves differently: a fix of one line in a long
method still scores in the 90s, and a faithful rewrite into LINQ can score 30. Read the diff,
not the number. What it can't see: logic moved into a helper or another member (the pair shows
the call, not the helper), types (a cast that changes a value, signed bytes), and library calls
that do the same thing by other names (`Matcher` and `Match`, `CharsetDecoder` and `Encoding`).
