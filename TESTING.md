# Testing

## In CI (every pull request)

- **Build** (`.github/workflows/build.yml`):
  - *Java reference*: checks `java/` is exactly Saxonica's zip (`tools/extract-source.sh`),
    compiles Saxon-HE 13.1 with Maven, and runs a smoke test (an XQuery through the Java).
  - *.NET build and tests*: builds with warnings as errors, checks code style
    (`dotnet format --verify-no-changes`), runs the xUnit tests, and packs the library.
- **CodeQL** (`codeql.yml`): code scanning of the workflows and the C# (not the Java original: SECURITY.md).

## The tests

`tests/Saxon.Tests` (xUnit v3), one test class per ported type, by namespace. A ported part's
tests check it against the Java original: values the Java source states (for example
`SaxonVersionTests.ItMatchesTheJavaSource` reads `Version.java`), and, as the port grows,
answers from the Java reference build for the same input.

## Conformance (to come)

Once XPath runs, the W3C test suites decide what "done" means:
[QT3](https://github.com/w3c/qt3tests) for XPath and XQuery, and the
[XSLT 3.0 test suite](https://github.com/w3c/xslt30-test). Saxonica's test drivers are in
`13/resources/saxon-resources-13.zip` (`drivers/java`); the port gets a C# driver, and CI
records the pass rate against the Java reference's on the same catalogue.
