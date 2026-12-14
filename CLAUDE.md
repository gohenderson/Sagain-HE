# CLAUDE.md: working on Sagain-HE

A transparent, idiomatic C# port of Saxon-HE 13.1. Read README.md, ARCHITECTURE.md (the rules
of the port), BUILDING.md, TESTING.md and SECURITY.md before changing things.

## How we work

- `main` is protected: every change goes through a pull request on a new branch; the owner
  squash-merges. Never approve deployments or releases; the owner runs releases.
- Commit messages: a short summary line in sentence case starting with the area ("Port: …",
  "CI: …", "Docs: …", "Java: …"), then a body explaining why.
- CI must be green before saying something's done: Java reference, .NET build and tests. (CodeQL
  runs weekly on main during the port phase, not on pull requests.)
- Add tests with every ported part, checked against the Java original where possible.
- Update ARCHITECTURE.md (and its "Differences") when the port departs from the Java.
- Every bug found in Saxon's Java goes into SAXON-BUGS.md in the same pull request that finds
  it (Java method, what goes wrong, how it was confirmed, the port's behaviour, the test, and
  "Reported to Saxonica: no"), and into the package's "Java bugs not kept" list in
  ARCHITECTURE.md. Don't fix a Java bug silently.

## Rules of the port

- A port of Saxon-HE 13.1 and no more (README.md, "Scope"): no new features, and no reworked
  algorithms, for speed or otherwise. Performance work ports Saxon's own code paths. Where a
  .NET library routine behaves differently from the Java one Saxon relies on, supply the Java
  behaviour and record it in ARCHITECTURE.md.
- `java/` is Saxonica's source, read-only. Change it only with `tools/extract-source.sh`.
- Every C# file starts with `// Ported from <java path> (Saxon-HE 13.1).` and the MPL notice.
- Idiomatic .NET (properties, nullable references, `IEnumerable`, .NET naming), keeping Saxon's
  behaviour exactly, including XPath's code-point strings and error codes.
- `net.sf.saxon.transpile` annotations are hints about Saxonica's .NET behaviour, not code to port.
- Keep to the .NET base library. A well-known, maintained NuGet package is fine for a big job
  .NET Framework 4.8 can't do (especially where Saxon itself uses a library); a few small
  functions are written instead. Each new package needs a reason in the PR (ARCHITECTURE.md,
  "Targets").
