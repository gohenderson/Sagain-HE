# Security

## Reporting a vulnerability

Please report it privately: **Security → Report a vulnerability** on this repository
(GitHub's private vulnerability reporting). Don't open a public issue. If the problem is in
Saxon itself (it happens with SaxonJ-HE too), please also tell Saxonica
(<https://saxonica.plan.io/>).

## What a processor like this has to be careful about

XSLT and XQuery read documents and run code that may come from someone else. As it grows, the
port keeps Saxon's defaults and makes the risky features opt-in:

- No external entities or DTD fetching unless enabled; `XmlReaderSettings` with
  `DtdProcessing.Prohibit`/`Ignore` and no `XmlResolver` by default.
- `doc()`, `unparsed-text()`, `collection()`, `xsl:result-document` and `fn:transform` go
  through resolvers the application controls; no network access by default.
- No reflexive calls into .NET (Saxon-HE has no Java extension functions either).
- Limits on recursion, regular expression backtracking and output size, as Saxon has.

## How the repository is checked

- **CodeQL** on every pull request and weekly (workflows, Java, C#), security-extended queries.
- **Dependabot**: security updates for NuGet, Maven and GitHub Actions; version updates for
  NuGet and Actions.
- **Secret scanning** with push protection.
- **Weekly Security report** (`security-report.yml`): vulnerable or outdated NuGet packages, open
  CodeQL alerts, and a newer Saxon-HE source upstream, as one issue assigned to the owner.
- Workflows pin every action to a commit SHA, check out without keeping credentials, and ask
  only for the permissions they need. Releases run in a protected environment.
