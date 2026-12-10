# Security

## Reporting a vulnerability

Please report it privately: **Security → Report a vulnerability** on this repository
(GitHub's private vulnerability reporting). Don't open a public issue. If the problem is in
Saxon itself (it happens with SaxonJ-HE too), please also tell Saxonica
(<https://saxonica.plan.io/>).

## What a processor like this has to be careful about

XSLT and XQuery read documents and run code that may come from someone else. As it grows, the
port keeps Saxon's defaults and makes the risky features opt-in:

- No external entities or DTD fetching unless enabled: `XmlReaderSettings` with no
  `XmlResolver` by default. `Configuration.BuildDocumentTree` reads the internal DTD subset
  (`DtdProcessing.Parse`, for entities and attribute defaults, as Saxon does) but fetches
  nothing outside the document, so external entities and external DTDs aren't read
  (`TinyTreeTests` checks this). Entity expansion is capped at ten million
  characters, against "billion laughs" documents.
  `DocumentBuilder.Build(XmlReader)` reads with the caller's reader and its settings, so
  those are the caller's choice there.
- `doc()`, `unparsed-text()`, serialization's parameter documents, `collection()`, `xsl:result-document` and `fn:transform` go
  through resolvers the application controls; no network access by default. The default
  resolver (`Lib.DirectResourceResolver`, through `Resource.ResourceLoader`) reads only
  `file:` URIs; an application that wants others sets `Configuration.ResourceResolver`.
- No reflexive calls into .NET (Saxon-HE has no Java extension functions either). A
  serialization method named by a class (`method="Q{…}my.Class"`), which the Java loads by
  name, isn't loaded: it fails with SXCH0004 as an unknown class does in the Java.
- Limits on recursion, regular expression backtracking and output size, as Saxon has.

## What CodeQL found in the Java original

A CodeQL scan of Saxon-HE 13.1's Java (the reference in `java/`, which isn't scanned in CI
because it's Saxonica's code and can't be changed here) flagged, among others: stylesheets
from user input (inherent in an XSLT processor; the API decides who supplies them), XML
external entities resolved in `resource/ActiveSAXSource` and `option/jdom2/JDOM2Transform`,
a path built from a query parameter in `functions/URIQueryParameters`, log injection in
`lib/SystemLogger`, and many loops comparing an `int` counter with a `long` bound
(`str/Twine*`, `value/Base64BinaryValue`, `regex/*`). The port handles each where it ports
that code: no external entities by default, resolver-controlled paths, sanitised log
messages, and matching integer widths.

## How the repository is checked

- **CodeQL** on every pull request and weekly (workflows and C#), security-extended queries.
- **Dependabot**: security updates for NuGet, Maven and GitHub Actions; version updates for
  NuGet and Actions.
- **Secret scanning** with push protection.
- **Weekly Security report** (`security-report.yml`): vulnerable or outdated NuGet packages, open
  CodeQL alerts, and a newer Saxon-HE source upstream, as one issue assigned to the owner.
- Workflows pin every action to a commit SHA, check out without keeping credentials, and ask
  only for the permissions they need. Releases run in a protected environment.
