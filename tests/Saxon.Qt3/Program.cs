// New in the port: the command line of the QT3 test driver (TESTING.md, "Conformance").
//
//   Saxon.Qt3 <qt3tests folder> [test set or prefix*] ... [--xquery] [--failures] [--summary <file>]
//
// Runs the XPath 3.1 test cases (with --xquery, the XQuery 3.1 ones) of the named test sets (all of them with none named) and
// prints, for each set, how many passed, failed, don't apply to Saxon-HE's XPath 3.1 (or XQuery 3.1), and
// weren't run because the driver can't set up their environment yet. --failures lists each
// failure and why; --summary appends a Markdown table to the file (GitHub's job summary).
// The exit code is 0 when the tests ran, whatever they gave, and 2 for bad arguments.

using System.Globalization;
using Saxon.Qt3;

var sets = new List<string>();
var showFailures = false;
var xquery = false;
string? summaryFile = null;
string? suite = null;
for (var i = 0; i < args.Length; i++)
{
    switch (args[i])
    {
        case "--xquery":
            xquery = true;
            break;
        case "--failures":
            showFailures = true;
            break;
        case "--summary" when i + 1 < args.Length:
            summaryFile = args[++i];
            break;
        default:
            if (args[i].StartsWith("--", StringComparison.Ordinal))
            {
                Console.Error.WriteLine("Usage: Saxon.Qt3 <qt3tests folder> [test set or prefix*] ... [--xquery] [--failures] [--summary <file>]");
                return 2;
            }
            if (suite is null)
            {
                suite = args[i];
            }
            else
            {
                sets.Add(args[i]);
            }
            break;
    }
}
if (suite is null || !File.Exists(Path.Combine(suite, "catalog.xml")))
{
    Console.Error.WriteLine("Usage: Saxon.Qt3 <qt3tests folder> [test set or prefix*] ... [--xquery] [--failures] [--summary <file>]");
    Console.Error.WriteLine("The folder must hold QT3's catalog.xml (https://github.com/w3c/qt3tests).");
    return 2;
}

var driver = new Qt3Driver(suite, xquery);
var results = driver.Run(sets);

var inv = CultureInfo.InvariantCulture;
Console.WriteLine($"{"Test set",-32} {"Passed",7} {"Failed",7} {"N/A",7} {"Not run",8}");
foreach (var set in results)
{
    Console.WriteLine(string.Format(inv, "{0,-32} {1,7} {2,7} {3,7} {4,8}", set.Name, set.Count(Outcome.Pass),
        set.Count(Outcome.Fail), set.Count(Outcome.NotApplicable), set.Count(Outcome.NotRun)));
}
int Total(Outcome o) => results.Sum(s => s.Count(o));
var passed = Total(Outcome.Pass);
var failed = Total(Outcome.Fail);
Console.WriteLine(string.Format(inv, "{0,-32} {1,7} {2,7} {3,7} {4,8}", "Total", passed, failed,
    Total(Outcome.NotApplicable), Total(Outcome.NotRun)));
var rate = passed + failed == 0 ? 0 : 100.0 * passed / (passed + failed);
Console.WriteLine(string.Format(inv, "Pass rate of the tests run: {0:0.0}% ({1} of {2})", rate, passed, passed + failed));
// Most failures so far are things the port says it hasn't got yet (NotSupportedException).
var notPorted = results.SelectMany(s => s.Results)
    .Count(r => r.Outcome == Outcome.Fail && r.Reason.Contains(nameof(NotSupportedException), StringComparison.Ordinal));
Console.WriteLine(string.Format(inv, "Failures from parts not ported yet: {0} of {1}", notPorted, failed));

if (showFailures)
{
    Console.WriteLine();
    foreach (var set in results)
    {
        foreach (var r in set.Results.Where(r => r.Outcome == Outcome.Fail))
        {
            Console.WriteLine($"FAIL {set.Name}/{r.Name}: {r.Reason}");
        }
    }
}

// Why tests weren't run, most common first: what the driver needs next.
var notRun = results.SelectMany(s => s.Results).Where(r => r.Outcome == Outcome.NotRun)
    .GroupBy(r => r.Reason).OrderByDescending(g => g.Count()).ToList();
if (notRun.Count > 0)
{
    Console.WriteLine();
    Console.WriteLine("Not run:");
    foreach (var g in notRun)
    {
        Console.WriteLine(string.Format(inv, "{0,7}  {1}", g.Count(), g.Key));
    }
}

if (summaryFile is not null)
{
    using var w = File.AppendText(summaryFile);
    w.WriteLine(xquery ? "### QT3 (XQuery 3.1)" : "### QT3 (XPath 3.1)");
    w.WriteLine();
    w.WriteLine("| Test set | Passed | Failed | N/A | Not run |");
    w.WriteLine("| --- | ---: | ---: | ---: | ---: |");
    foreach (var set in results)
    {
        w.WriteLine(string.Format(inv, "| {0} | {1} | {2} | {3} | {4} |", set.Name, set.Count(Outcome.Pass),
            set.Count(Outcome.Fail), set.Count(Outcome.NotApplicable), set.Count(Outcome.NotRun)));
    }
    w.WriteLine(string.Format(inv, "| **Total** | **{0}** | **{1}** | **{2}** | **{3}** |", passed, failed,
        Total(Outcome.NotApplicable), Total(Outcome.NotRun)));
    w.WriteLine();
    w.WriteLine(string.Format(inv, "Pass rate of the tests run: {0:0.0}% ({1} of {2}). Failures from parts not ported yet: {3} of {4}.",
        rate, passed, passed + failed, notPorted, failed));
    w.WriteLine();
}
return 0;
