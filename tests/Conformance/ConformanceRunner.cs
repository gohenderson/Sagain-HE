// New in the port: the command line the QT3 and XSLT 3.0 test drivers share (TESTING.md,
// "Conformance"): running the test cases, each on its own thread with a time limit, in a worker
// process that a supervisor replaces when a test case runs out of time or the process dies;
// printing the counts; and checking the failures against a list of the known ones.
//
// A test case that runs too long can't be stopped inside the process (.NET has no
// Thread.Abort, and Saxon has no way to cancel a transformation or query), so the worker
// reports it and exits, and the supervisor starts a new worker at the next test case. A test
// case that kills the process (a stack overflow can't be caught) fails the same way.

using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using System.Text;

namespace Sagain.Conformance;

/// <summary>What a driver tells the shared command line about itself.</summary>
/// <param name="Program">The program's name, for the usage message.</param>
/// <param name="SuiteHint">What the suite folder must hold, for the usage message.</param>
/// <param name="Flags">The driver's own options, such as <c>--xquery</c>, which take no value.</param>
/// <param name="Title">The job summary's heading, given the driver's options that were set.</param>
/// <param name="Plan">The test cases of the named test sets (all with none named), in order.</param>
/// <param name="NotPorted">Whether a failure comes from a part the port hasn't got yet.</param>
internal sealed record DriverInfo(
    string Program,
    string SuiteHint,
    IReadOnlyList<string> Flags,
    Func<ISet<string>, string> Title,
    Func<string, ISet<string>, IReadOnlyCollection<string>, IEnumerable<PlannedTest>> Plan,
    Func<TestResult, bool> NotPorted);

/// <summary>The drivers' shared command line.</summary>
internal static class ConformanceRunner
{
    // How long a test case may run before it fails (a loop that doesn't end), unless --timeout says.
    private static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(30);

    // Each test case runs on a thread with a big stack, for deeply recursive stylesheets and queries.
    private const int StackSize = 256 * 1024 * 1024;

    // The exit code of a worker that left a test case running when it ran out of time.
    private const int WorkerTimedOut = 3;

    /// <summary>Runs the program; the exit code is 0, 1 when the known failures don't match, or 2 for bad arguments.</summary>
    public static int Run(string[] args, DriverInfo driver)
    {
        var usage = "Usage: " + driver.Program + " <suite folder> [test set or prefix*] ..." +
                    string.Concat(driver.Flags.Select(f => " [" + f + "]")) +
                    " [--failures] [--summary <file>] [--expected-failures <file>] [--write-failures <file>]" +
                    " [--timeout <seconds>] [--in-process]";
        var sets = new List<string>();
        var flags = new HashSet<string>(StringComparer.Ordinal);
        var showFailures = false;
        var inProcess = false;
        string? summaryFile = null;
        string? expectedFile = null;
        string? writeFile = null;
        string? suite = null;
        int? workerSkip = null;
        var timeout = DefaultTimeout;
        for (var i = 0; i < args.Length; i++)
        {
            var arg = args[i];
            var hasValue = i + 1 < args.Length;
            switch (arg)
            {
                case "--failures":
                    showFailures = true;
                    break;
                case "--in-process":
                    inProcess = true;
                    break;
                case "--summary" when hasValue:
                    summaryFile = args[++i];
                    break;
                case "--expected-failures" when hasValue:
                    expectedFile = args[++i];
                    break;
                case "--write-failures" when hasValue:
                    writeFile = args[++i];
                    break;
                case "--timeout" when hasValue && double.TryParse(args[i + 1], NumberStyles.Float, CultureInfo.InvariantCulture, out var seconds) && seconds > 0:
                    timeout = TimeSpan.FromSeconds(seconds);
                    i++;
                    break;
                // Used by the supervisor only: run as a worker, after the first n test cases.
                case "--worker" when hasValue && int.TryParse(args[i + 1], NumberStyles.None, CultureInfo.InvariantCulture, out var skip):
                    workerSkip = skip;
                    i++;
                    break;
                default:
                    if (driver.Flags.Contains(arg))
                    {
                        flags.Add(arg);
                    }
                    else if (arg.StartsWith("--", StringComparison.Ordinal))
                    {
                        Console.Error.WriteLine(usage);
                        return 2;
                    }
                    else if (suite is null)
                    {
                        suite = arg;
                    }
                    else
                    {
                        sets.Add(arg);
                    }
                    break;
            }
        }
        if (suite is null || !File.Exists(Path.Combine(suite, "catalog.xml")))
        {
            Console.Error.WriteLine(usage);
            Console.Error.WriteLine(driver.SuiteHint);
            return 2;
        }
        // Read the list first, so that a missing file is found before the tests run.
        ExpectedFailures? expected = null;
        if (expectedFile is not null && workerSkip is null)
        {
            if (!File.Exists(expectedFile))
            {
                Console.Error.WriteLine("No such file: " + expectedFile);
                return 2;
            }
            expected = ExpectedFailures.Read(expectedFile);
        }

        if (workerSkip is { } n)
        {
            RunWorker(driver.Plan(suite, flags, sets), n, timeout);
            return 0;
        }

        var results = inProcess
            ? RunInProcess(driver.Plan(suite, flags, sets), timeout)
            : RunSupervised(args, timeout);
        if (results is null)
        {
            return 2;
        }
        Report(results, driver, flags, showFailures, summaryFile);
        if (writeFile is not null)
        {
            WriteFailures(results, writeFile);
        }
        return expected is null ? 0 : expected.Check(results, summaryFile);
    }

    // Runs a test case on its own thread, giving its result, or null if it ran out of time
    // (leaving the thread running: nothing can stop it).
    private static TestResult? RunOne(PlannedTest test, TimeSpan timeout)
    {
        if (test.Known is not null)
        {
            return test.Known;
        }
        TestResult? result = null;
        var thread = new Thread(() =>
        {
            try
            {
                result = test.Run!();
            }
            catch (Exception e) when (e is not OutOfMemoryException)
            {
                result = new TestResult(test.Name, Outcome.Fail, "driver: " + e.GetType().Name + ": " + e.Message);
            }
        }, StackSize)
        {
            IsBackground = true,
        };
        thread.Start();
        return thread.Join(timeout) ? result ?? new TestResult(test.Name, Outcome.Fail, "driver: no result") : null;
    }

    private static TestResult TimedOut(string name, TimeSpan timeout) =>
        new(name, Outcome.Fail, "timed out after " + timeout.TotalSeconds.ToString(CultureInfo.InvariantCulture) + "s");

    // Everything in this process, for running under a debugger: a test case that runs out of
    // time is left running in the background, and one that kills the process ends the run.
    private static List<TestSetResult> RunInProcess(IEnumerable<PlannedTest> plan, TimeSpan timeout)
    {
        var collector = new Collector();
        foreach (var test in plan)
        {
            collector.Add(test.Set, RunOne(test, timeout) ?? TimedOut(test.Name, timeout));
        }
        return collector.Finish();
    }

    // The worker's side: runs the test cases after the first `skip`, writing to standard output
    // a line before each ("S", its number, set and name) and after it ("R", its number, outcome
    // and reason), then "D" when they're all done. Anything else the engine writes there goes
    // nowhere. When a test case runs out of time, the worker reports it and exits.
    private static void RunWorker(IEnumerable<PlannedTest> plan, int skip, TimeSpan timeout)
    {
        var output = new StreamWriter(Console.OpenStandardOutput(), new UTF8Encoding(false)) { AutoFlush = true, NewLine = "\n" };
        Console.SetOut(TextWriter.Null);
        var index = 0;
        foreach (var test in plan)
        {
            if (index >= skip)
            {
                output.WriteLine(string.Join('\t', "S", index.ToString(CultureInfo.InvariantCulture), Escape(test.Set), Escape(test.Name)));
                var result = RunOne(test, timeout);
                var reported = result ?? TimedOut(test.Name, timeout);
                output.WriteLine(string.Join('\t', "R", index.ToString(CultureInfo.InvariantCulture),
                    reported.Outcome.ToString(), Escape(reported.Reason)));
                if (result is null)
                {
                    output.Flush();
                    Environment.Exit(WorkerTimedOut);
                }
            }
            index++;
        }
        output.WriteLine("D");
    }

    // The supervisor's side: runs workers until every test case has a result. A worker that
    // exits during a test case (a crash) or stops answering fails that test case, and a new
    // worker starts after it.
    private static List<TestSetResult>? RunSupervised(string[] args, TimeSpan timeout)
    {
        var host = Environment.ProcessPath!;
        var prefix = new List<string>();
        var entry = Assembly.GetEntryAssembly()!.Location;
        // Run with "dotnet Saxon.Qt3.dll": the worker needs the assembly too.
        if (!string.Equals(Path.GetFileNameWithoutExtension(host), Path.GetFileNameWithoutExtension(entry), StringComparison.OrdinalIgnoreCase))
        {
            prefix.Add(entry);
        }
        // A worker answers within the timeout, or soon after when a test case runs out of time.
        var silence = timeout * 2 + TimeSpan.FromSeconds(30);
        var collector = new Collector();
        var next = 0;
        while (true)
        {
            var psi = new ProcessStartInfo(host)
            {
                UseShellExecute = false,
                RedirectStandardOutput = true,
                StandardOutputEncoding = new UTF8Encoding(false),
            };
            foreach (var a in prefix.Concat(args).Concat(["--worker", next.ToString(CultureInfo.InvariantCulture)]))
            {
                psi.ArgumentList.Add(a);
            }
            using var process = Process.Start(psi)!;
            var lines = new BlockingCollection<string?>();
            var reader = new Thread(() =>
            {
                for (var line = process.StandardOutput.ReadLine(); line is not null; line = process.StandardOutput.ReadLine())
                {
                    lines.Add(line);
                }
                lines.Add(null);
            })
            {
                IsBackground = true,
            };
            reader.Start();

            (int Index, string Set, string Name)? running = null;
            var done = false;
            var progressed = false;
            var stalled = false;
            while (true)
            {
                if (!lines.TryTake(out var line, silence))
                {
                    stalled = true;
                    process.Kill(entireProcessTree: true);
                    break;
                }
                if (line is null)
                {
                    break;
                }
                var fields = line.Split('\t');
                switch (fields[0])
                {
                    case "S" when fields.Length == 4:
                        running = (int.Parse(fields[1], CultureInfo.InvariantCulture), Unescape(fields[2]), Unescape(fields[3]));
                        break;
                    case "R" when fields.Length == 4 && running is { } r:
                        collector.Add(r.Set, new TestResult(r.Name, Enum.Parse<Outcome>(fields[2]), Unescape(fields[3])));
                        next = r.Index + 1;
                        running = null;
                        progressed = true;
                        break;
                    case "D":
                        done = true;
                        break;
                    default:
                        break;
                }
            }
            process.WaitForExit();
            if (done)
            {
                return collector.Finish();
            }
            if (running is { } crashed)
            {
                collector.Add(crashed.Set, new TestResult(crashed.Name, Outcome.Fail, stalled
                    ? "the test driver stopped answering during this test"
                    : "the test driver's process died during this test (exit code " + process.ExitCode.ToString(CultureInfo.InvariantCulture) + ")"));
                next = crashed.Index + 1;
            }
            else if (!progressed)
            {
                Console.Error.WriteLine("The test driver's worker stopped (exit code " +
                                        process.ExitCode.ToString(CultureInfo.InvariantCulture) + ") before running a test.");
                return null;
            }
        }
    }

    private static string Escape(string s) =>
        s.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("\t", "\\t", StringComparison.Ordinal)
            .Replace("\n", "\\n", StringComparison.Ordinal).Replace("\r", "\\r", StringComparison.Ordinal);

    private static string Unescape(string s)
    {
        var sb = new StringBuilder(s.Length);
        for (var i = 0; i < s.Length; i++)
        {
            if (s[i] == '\\' && i + 1 < s.Length)
            {
                i++;
                sb.Append(s[i] switch
                {
                    't' => '\t',
                    'n' => '\n',
                    'r' => '\r',
                    _ => s[i],
                });
            }
            else
            {
                sb.Append(s[i]);
            }
        }
        return sb.ToString();
    }

    // Gathers the results into test sets, in order, printing each set's count as it ends.
    private sealed class Collector
    {
        private readonly List<TestSetResult> _sets = [];
        private string? _set;
        private List<TestResult> _results = [];

        public void Add(string set, TestResult result)
        {
            if (set != _set)
            {
                End();
                _set = set;
                _results = [];
            }
            _results.Add(result);
        }

        public List<TestSetResult> Finish()
        {
            End();
            return _sets;
        }

        private void End()
        {
            if (_set is not null)
            {
                var r = new TestSetResult(_set, _results);
                Console.Error.WriteLine($"{r.Name}: {r.Count(Outcome.Pass)} of {r.Results.Count} passed");
                _sets.Add(r);
                _set = null;
            }
        }
    }

    private static void Report(List<TestSetResult> results, DriverInfo driver, ISet<string> flags, bool showFailures, string? summaryFile)
    {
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
        var notPorted = results.SelectMany(s => s.Results).Count(r => r.Outcome == Outcome.Fail && driver.NotPorted(r));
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
            w.WriteLine("### " + driver.Title(flags));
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
    }

    // Every failure, one "set/test-case" line each with its reason as a comment: a start for
    // the list of known failures.
    private static void WriteFailures(List<TestSetResult> results, string file)
    {
        using var w = new StreamWriter(file, false, new UTF8Encoding(false)) { NewLine = "\n" };
        foreach (var set in results)
        {
            foreach (var r in set.Results.Where(r => r.Outcome == Outcome.Fail))
            {
                var reason = r.Reason.ReplaceLineEndings(" ");
                w.WriteLine(set.Name + "/" + r.Name + "  # " + (reason.Length > 160 ? reason[..160] + "..." : reason));
            }
        }
    }
}

/// <summary>
/// The test cases known to fail (a file of "set/test-case" lines; "#" starts a comment). A run
/// matches the list when every test case that failed is on it and every test case on it, in the
/// test sets that ran, failed: a new failure is a regression, and a listed test case that now
/// passes, doesn't apply or isn't there any more should come off the list.
/// </summary>
internal sealed class ExpectedFailures
{
    private readonly string _file;
    private readonly HashSet<string> _ids;

    private ExpectedFailures(string file, HashSet<string> ids)
    {
        _file = file;
        _ids = ids;
    }

    public static ExpectedFailures Read(string file)
    {
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var raw in File.ReadLines(file))
        {
            var hash = raw.IndexOf('#', StringComparison.Ordinal);
            var line = (hash >= 0 ? raw[..hash] : raw).Trim();
            if (line.Length > 0)
            {
                ids.Add(line);
            }
        }
        return new ExpectedFailures(file, ids);
    }

    /// <summary>Prints (and adds to the job summary) what doesn't match; 1 if anything doesn't, else 0.</summary>
    public int Check(IReadOnlyList<TestSetResult> results, string? summaryFile)
    {
        var outcomes = new Dictionary<string, TestResult>(StringComparer.Ordinal);
        foreach (var set in results)
        {
            foreach (var r in set.Results)
            {
                outcomes[set.Name + "/" + r.Name] = r;
            }
        }
        var setsRun = results.Select(s => s.Name).ToHashSet(StringComparer.Ordinal);
        var unexpected = outcomes.Where(kv => kv.Value.Outcome == Outcome.Fail && !_ids.Contains(kv.Key))
            .Select(kv => kv.Key + ": " + kv.Value.Reason).ToList();
        var stale = _ids.Where(id => setsRun.Contains(id[..Math.Max(0, id.IndexOf('/', StringComparison.Ordinal))]))
            .Select(id => outcomes.TryGetValue(id, out var r)
                ? r.Outcome == Outcome.Fail ? null : id + ": " + Describe(r.Outcome)
                : id + ": no such test case")
            .OfType<string>().Order(StringComparer.Ordinal).ToList();

        var report = new StringBuilder();
        if (unexpected.Count == 0 && stale.Count == 0)
        {
            report.AppendLine(CultureInfo.InvariantCulture, $"Every failure is a known one ({_file}).");
        }
        if (unexpected.Count > 0)
        {
            report.AppendLine(CultureInfo.InvariantCulture, $"{unexpected.Count} failures that aren't in {_file} (regressions, or new known failures to list there with why):");
            foreach (var u in unexpected)
            {
                report.AppendLine("- " + u.ReplaceLineEndings(" "));
            }
        }
        if (stale.Count > 0)
        {
            report.AppendLine(CultureInfo.InvariantCulture, $"{stale.Count} test cases in {_file} that didn't fail (take them off the list):");
            foreach (var s in stale)
            {
                report.AppendLine("- " + s);
            }
        }
        Console.WriteLine();
        Console.Write(report.ToString());
        if (summaryFile is not null)
        {
            File.AppendAllText(summaryFile, report.ToString().Replace("\r", "", StringComparison.Ordinal) + "\n");
        }
        return unexpected.Count == 0 && stale.Count == 0 ? 0 : 1;
    }

    private static string Describe(Outcome outcome) => outcome switch
    {
        Outcome.Pass => "passes now",
        Outcome.NotApplicable => "doesn't apply",
        Outcome.NotRun => "isn't run",
        _ => outcome.ToString(),
    };
}
