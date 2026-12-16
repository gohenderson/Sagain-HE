// New in the port: the command line of the XSLT 3.0 test driver (TESTING.md, "Conformance").
//
//   Sagain.Xslt30 <xslt30-test folder> [test set or prefix*] ... [--failures] [--summary <file>]
//                [--expected-failures <file>] [--write-failures <file>] [--timeout <seconds>] [--in-process]
//
// Runs the XSLT 3.0 test cases of the named test sets (all of them with none named) and prints,
// for each set, how many passed, failed, don't apply to Saxon-HE's XSLT 3.0, and weren't run
// because the driver can't set up their environment yet. The options are the QT3 driver's
// (tests/Saxon.Qt3/Program.cs), and so is the exit code.

using Sagain.Conformance;
using Sagain.Xslt30;

return ConformanceRunner.Run(args, new DriverInfo(
    Program: "Sagain.Xslt30",
    SuiteHint: "The folder must hold the suite's catalog.xml (https://github.com/w3c/xslt30-test).",
    Flags: [],
    Title: _ => "XSLT 3.0",
    Plan: (suite, _, sets) => new XsltDriver(suite).Plan(sets),
    // Most failures so far are things the port says it hasn't got yet (NotSupportedException, or
    // the stylesheet compiler's SXNP0001).
    NotPorted: r => r.Reason.Contains(nameof(NotSupportedException), StringComparison.Ordinal) ||
                    r.Reason.Contains("SXNP0001", StringComparison.Ordinal)));
