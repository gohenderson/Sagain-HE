// New in the port: what the QT3 and XSLT 3.0 test drivers share (TESTING.md, "Conformance"):
// the outcome of a test case, and a test case waiting to be run.

using Sagain.Api;
using Sagain.Om;

namespace Sagain.Conformance;

/// <summary>What a test case gave.</summary>
internal enum Outcome
{
    Pass,

    /// <summary>A wrong result, a wrong error code, a crash, or a test that ran out of time.</summary>
    Fail,

    /// <summary>The test case is for another language, version or optional feature Saxon-HE lacks.</summary>
    NotApplicable,

    /// <summary>The driver can't set up the test case or check its result yet.</summary>
    NotRun,
}

/// <summary>One test case's outcome, with why when it didn't pass.</summary>
internal sealed record TestResult(string Name, Outcome Outcome, string Reason);

/// <summary>A test set's outcomes.</summary>
internal sealed record TestSetResult(string Name, IReadOnlyList<TestResult> Results)
{
    public int Count(Outcome outcome) => Results.Count(r => r.Outcome == outcome);
}

/// <summary>
/// A test case of a test set, in the order the driver runs them: either its outcome already
/// (<see cref="Known"/>, for a test case that doesn't apply) or how to run it.
/// </summary>
internal sealed record PlannedTest(string Set, string Name, TestResult? Known, Func<TestResult>? Run)
{
    /// <summary>A test case that doesn't apply, or can't be run, for the reason given.</summary>
    public static PlannedTest Skipped(string set, string name, Outcome outcome, string reason) =>
        new(set, name, new TestResult(name, outcome, reason), null);

    /// <summary>A test case to run.</summary>
    public static PlannedTest ToRun(string set, string name, Func<TestResult> run) => new(set, name, null, run);
}

/// <summary>A test case the driver can't run yet.</summary>
internal sealed class DriverException(string message) : Exception(message);

/// <summary>Error codes, as the drivers report them and the catalogues expect them.</summary>
internal static class ErrorCodes
{
    private const string Err = "http://www.w3.org/2005/xqt-errors";

    /// <summary>A code as a driver reports it: the local part for the standard error namespace, otherwise Q{uri}local.</summary>
    public static string Name(StructuredQName? code) =>
        code is null ? "(no code)" : code.Uri == Err ? code.LocalPart : code.EQName;

    /// <summary>A code as a driver reports it, from s9api's QName.</summary>
    public static string Name(QName? code) =>
        code is null ? "(no code)" : code.Uri == Err ? code.LocalName : "Q{" + code.Uri + "}" + code.LocalName;

    /// <summary>
    /// Whether an expected code (the catalogue's: "*", a local name in the standard error
    /// namespace, an EQName, or a prefixed name) is the one reported.
    /// </summary>
    public static bool Matches(string? expected, string? actual)
    {
        if (expected is null || actual is null)
        {
            return false;
        }
        expected = expected.Trim();
        if (expected == "*")
        {
            return true;
        }
        if (expected.StartsWith("Q{" + Err + "}", StringComparison.Ordinal))
        {
            return expected[(Err.Length + 3)..] == actual;
        }
        if (!expected.StartsWith("Q{", StringComparison.Ordinal) && expected.Contains(':', StringComparison.Ordinal))
        {
            // A prefixed name: the catalogue doesn't say what its prefix is bound to, so only the
            // local parts are compared.
            var local = expected[(expected.IndexOf(':', StringComparison.Ordinal) + 1)..];
            return actual == local || actual.EndsWith("}" + local, StringComparison.Ordinal);
        }
        return expected == actual;
    }
}
