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

| Status | Meaning |
|---|---|
| Ported | A C# header names the Java file. Several C# files can name one Java file: they're listed together and their lines summed. |
| Ported in part | Every C# file that names it says `(in part)` or similar. |
| Java only | No C# header names it: not ported yet, or folded into another file without saying so. `package-info.java` (package documentation) is labelled as such, and a Java file a C# header cites as "Modelled on" says which. |
| Left out | A package ARCHITECTURE.md says the port leaves out or replaces (`NOT_PORTED_PACKAGES` in the script): `transpile`, `dom`, `option.axiom`, `jdom2`, `xom`, `dom4j`; or a file for one of Java's own platform APIs that .NET has its own of (`JAVA_PLATFORM`): JAXP, SAX, StAX, `java.util.regex`, Java iterables and the like. The reason is beside it. |
| JAXP (Java XML API) | A left-out file for JAXP, the Java API for XML Processing (`JAXP_REASONS`): its transformer and XPath APIs, SAX, StAX, DOM and datatypes. Saxon implements them so Java code written against the standard API can use it; .NET has no such API to implement. The page hides them at first. |
| Needs Saxon-PE/EE | A file only Saxon-PE or Saxon-EE uses (`NEEDS_PE_EE`): XPath, XSLT and XQuery 4.0 (which need PE), XQuery Update, streaming, schema validation, the EE optimizer, SEF export and PE's extensions. A Saxon-HE port can't have them, so the page hides them at first. The reason is beside it. |
| C# only | `// New in the port`: there's no Java file. |

The script warns when a header names a Java file `java/` doesn't have.

## The numbers

- **Lines**: by default the lines left after blank lines and comments are taken out ("Count:
  Code lines"), or every line of the file ("All lines"). Code lines are the default because
  Saxon's Javadoc is often longer than the port's XML documentation, which made nearly every
  file look much shorter in C#.
- **% diff**: (C# lines − Java lines) / Java lines. Its color in the chart goes from green (0%)
  through amber to red (100% or more); a row with no file on the other side is dark red, a
  left-out one gray, one that needs Saxon-PE or EE slate blue, and a JAXP one purple. Sorting by it sorts by size, ignoring the sign, with a
  missing side as the largest.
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
- Filters, which narrow the chart as well as the table:
  - a box under each column header. Number columns take comparisons: `>50`, `<=10`, `=0`,
    `!=1`, a range `10-50`, and commas for "any of" (`<5, >200`). The % diff filter compares
    the size of the difference, as its sort does, and a row missing a side counts as larger
    than any number (or type `no C#` / `no Java`). Text columns take words that must all
    appear, `!word` for one that mustn't, and `(empty)` / `!(empty)` (for example, notes not
    written yet);
  - the search box, which matches paths, statuses and notes in any column;
  - the tiles at the top, which show or hide each status. Each tile also gives its share of the
    Java lines shown, so a hidden status is left out of the whole. "Needs Saxon-PE/EE" and "JAXP"
    start hidden: with them, the shares are of what a Saxon-HE port on .NET could have.
  "Clear filters" resets them all (and hides those two again).
- **Compare** opens both files side by side, read from GitHub (raw.githubusercontent.com) at
  the commit the report was built from, or `main` if that commit isn't on GitHub. "Aligned by
  member" pads the two files so each matched member starts on the same row, the way a source
  map lines up generated code with its source: green is matched, amber matched but out of
  order (click to jump to it), red a Java member with no C# match, blue a C# member with no
  Java one. The outline on the left lists the Java members; click one to go to it. "Plain"
  shows the files as they are.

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
  (renames, which ARCHITECTURE.md asks to be documented that way), and so are the overrides of
  a virtual or abstract member whose doc comment names one (`Expression.EqualsExpression`,
  "Java's subclasses override `<c>equals()</c>`"): the overrides needn't say it again.

What it can't see: a member split into several, or merged, or moved to another C# file the
header doesn't name. Those show as unmatched, so a low percentage is a place to look, not
proof of a gap.

## Notes

`notes.json` holds the Notes column, keyed by the Java path relative to `java/src/main/java`
(`net/sf/saxon/Foo.java`), or by the C# path (`src/Saxon/Api/Feature.cs`) for a C#-only row.
A value is the note, or an object with a `note` field and whatever else is useful (the commit it
was written against, say). The script only reads this file, so regenerating the page never loses
a note; a note whose key matches no row is kept, and the script and page say so. The `--json`
output lists every row with its key, which is what a pass that writes notes works from.
