// New in the port: the error reporter of SaxonCS's published API, a delegate where the Java has
// the lib.ErrorReporter interface (IErrorReporter).
// C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Lib;

namespace Saxon.Api;

/// <summary>Reports an error or warning: what compilers, transformers and queries give their errors to.</summary>
/// <param name="error">The error.</param>
public delegate void ErrorReporter(Error error);

/// <summary>An <see cref="IErrorReporter"/> that calls an <see cref="ErrorReporter"/>.</summary>
internal sealed class ErrorReporterWrapper(ErrorReporter reporter) : IErrorReporter
{
    public ErrorReporter Reporter { get; } = reporter ?? throw new ArgumentNullException(nameof(reporter));

    public void Report(IXmlProcessingError processingError) => Reporter(new Error(processingError));

    /// <summary>An engine reporter for a delegate, or null for null.</summary>
    public static IErrorReporter? Wrap(ErrorReporter? reporter) => reporter is null ? null : new ErrorReporterWrapper(reporter);

    /// <summary>The delegate an engine reporter is, or one that calls it.</summary>
    public static ErrorReporter? Unwrap(IErrorReporter? reporter) => reporter switch
    {
        null => null,
        ErrorReporterWrapper w => w.Reporter,
        _ => e => reporter.Report(e.Implementation),
    };
}
