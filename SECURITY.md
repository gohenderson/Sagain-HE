# Security

## Reporting a vulnerability

Please report it privately: **Security → Report a vulnerability** on this repository
(GitHub's private vulnerability reporting). Don't open a public issue. If the problem is in
Saxon itself (it happens with SaxonJ-HE too), please also tell Saxonica
(<https://saxonica.plan.io/>).

## What a processor like this has to be careful about

XSLT and XQuery read documents and run code that may come from someone else. As it grows, the
port keeps Saxon's defaults and makes the risky features opt-in:

- External DTDs and external entities are read, as Saxon-HE on Java reads them, but only
  through the resource resolvers: `Configuration.ResourceResolver` if the application sets
  one, then `Lib.DirectResourceResolver`, which reads only `file:` URIs. So a document can
  pull in local files it names (as with Java Saxon: parse only documents you'd let read those
  files), but nothing is fetched from the network unless the application's resolver does it;
  an entity or DTD neither resolver can read is a parse error (SXXP0003). To refuse external
  entities and DTDs altogether, set a `ResourceResolver` that throws for requests whose
  `Nature` is `ResourceRequest.ExternalEntityNature`. `TinyTreeTests` checks all of this.
  Entity expansion is capped at ten million characters, against "billion laughs" documents.
  `DocumentBuilder.Build(XmlReader)` reads with the caller's reader and its settings, so
  those are the caller's choice there.
- `doc()`, `unparsed-text()`, serialization's parameter documents, `collection()`, `xsl:result-document` and `fn:transform` go
  through resolvers the application controls; no network access by default. The default
  resolver (`Lib.DirectResourceResolver`, through `Resource.ResourceLoader`) reads only
  `file:` URIs; an application that wants others sets `Configuration.ResourceResolver`.
- No reflexive calls into .NET (Saxon-HE has no Java extension functions either). A
  serialization method named by a class (`method="Q{…}my.Class"`), which the Java loads by
  name, isn't loaded: it fails with SXCH0004 as an unknown class does in the Java.
- Limits on regular expression backtracking and output size, as Saxon has.
- Recursion too deep for the thread's stack is an error (SXLM0001), not a stack overflow, which
  in .NET would end the process: applying templates down a deeply nested document (the
  identity transformation included), runaway recursion in templates and functions, and
  copying or comparing deep trees all check for stack first, and an error raised deep in a
  recursion uses no stack on its way out (ARCHITECTURE.md, "Deep recursion"). How deep a
  document can be depends on the stack: about 490 levels for an identity transformation on a
  1 MB stack. A stylesheet, query, XPath expression or regular expression that is itself
  nested too deeply to compile is an error too (a static error, SXLM0001; SXRE0001 for a
  regular expression), including one compiled by `xsl:evaluate`: a few hundred levels of
  nesting compile with a 1 MB stack, a few thousand with 8 MB. Run a stylesheet or query on
  a stack no smaller than the one it was compiled on: evaluating a deeply nested expression
  that compiled on a larger stack isn't checked at every level. Compiling a very deeply nested
  expression can still take a long time, so limit the length of expressions that come from a
  source you don't trust.
- A document nested more than 32,767 deep is refused (the tiny tree can't hold it).

## What CodeQL found in the Java original

A CodeQL scan of Saxon-HE 13.1's Java (the reference in `java/`, which isn't scanned in CI
because it's Saxonica's code and can't be changed here) flagged, among others: stylesheets
from user input (inherent in an XSLT processor; the API decides who supplies them), XML
external entities resolved in `resource/ActiveSAXSource` and `option/jdom2/JDOM2Transform`,
a path built from a query parameter in `functions/URIQueryParameters`, log injection in
`lib/SystemLogger`, and many loops comparing an `int` counter with a `long` bound
(`str/Twine*`, `value/Base64BinaryValue`, `regex/*`). The port handles each where it ports
that code: external entities only through the resource resolvers (`file:` only by default),
resolver-controlled paths, sanitised log messages, and matching integer widths.

## How the repository is checked

- **CodeQL** weekly on `main` and on demand (workflows and C#), security-extended queries. It
  runs per pull request again once the port phase is over.
- **Dependabot**: security updates for NuGet, Maven and GitHub Actions; version updates for
  NuGet and Actions.
- **Secret scanning** with push protection.
- **Weekly Security report** (`security-report.yml`): vulnerable or outdated NuGet packages, open
  CodeQL alerts, and a newer Saxon-HE source upstream, as one issue assigned to the owner.
  Outdated test packages on .NET 6 and 7 are left out: they are held back on purpose, as newer
  ones need .NET 8 (`Directory.Packages.props`). Vulnerable packages are reported on every target.
- Workflows pin every action to a commit SHA, check out without keeping credentials, and ask
  only for the permissions they need. Releases run in a protected environment.
