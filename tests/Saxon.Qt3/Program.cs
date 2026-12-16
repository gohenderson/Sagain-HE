// New in the port: the command line of the QT3 test driver (TESTING.md, "Conformance").
//
//   Sagain.Qt3 <qt3tests folder> [test set or prefix*] ... [--xquery] [--failures] [--summary <file>]
//             [--expected-failures <file>] [--write-failures <file>] [--timeout <seconds>] [--in-process]
//
// Runs the XPath 3.1 test cases (with --xquery, the XQuery 3.1 ones) of the named test sets (all
// of them with none named) and prints, for each set, how many passed, failed, don't apply to
// Saxon-HE's XPath 3.1 (or XQuery 3.1), and weren't run because the driver can't set up their
// environment yet. --failures lists each failure and why; --summary appends a Markdown table to
// the file (GitHub's job summary). --expected-failures checks the failures against a list of the
// known ones (Sagain.Conformance.ExpectedFailures), and --write-failures writes such a list.
// Each test case has --timeout seconds (30 by default) and runs in a worker process that is
// replaced if it runs out of time or dies; --in-process runs everything in this process instead.
// The exit code is 0 when the tests ran (and, with --expected-failures, the failures are the known
// ones), 1 when the failures aren't the known ones, and 2 for bad arguments.

using Sagain.Conformance;
using Sagain.Qt3;

return ConformanceRunner.Run(args, new DriverInfo(
    Program: "Sagain.Qt3",
    SuiteHint: "The folder must hold QT3's catalog.xml (https://github.com/w3c/qt3tests).",
    Flags: ["--xquery"],
    Title: flags => flags.Contains("--xquery") ? "QT3 (XQuery 3.1)" : "QT3 (XPath 3.1)",
    Plan: (suite, flags, sets) => new Qt3Driver(suite, flags.Contains("--xquery")).Plan(sets),
    // Most failures so far are things the port says it hasn't got yet (NotSupportedException).
    NotPorted: r => r.Reason.Contains(nameof(NotSupportedException), StringComparison.Ordinal)));
