// Ported from net/sf/saxon/lib/StandardErrorReporter.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Globalization;
using System.Text;
using Sagain.Api;
using Sagain.Expr;
using Sagain.Expr.Instruct;
using Sagain.Expr.Parser;
using Sagain.Om;
using Sagain.Trans;
using Sagain.Tree;
using Sagain.Tree.Util;

namespace Sagain.Lib;

/// <summary>
/// The default error reporter: writes errors and warnings to a <see cref="Logger"/>, in the
/// form Saxon uses on the command line. (Java <c>StandardErrorReporter</c>.)
/// </summary>
/// <remarks>
/// <see cref="ConstructFirstLine"/> and <see cref="FormatExtraContext"/> are static, as nothing
/// in them depends on the reporter.
/// </remarks>
internal class StandardErrorReporter : StandardDiagnostics, IErrorReporter
{
    private readonly HashSet<string> _warningsIssued = [];
    private HashSet<StructuredQName>? _suppressedWarnings;
    private int _warningCount;

    /// <summary>A reporter that writes to standard error.</summary>
    public StandardErrorReporter()
    {
    }

    /// <summary>A reporter that writes to a logger.</summary>
    public StandardErrorReporter(Logger logger)
    {
        Logger = logger;
    }

    /// <summary>Where errors and warnings are written.</summary>
    public Logger Logger { get; set; } = new StandardLogger();

    /// <summary>How many warnings are written; after these, one more line says no more will be. 25 by default.</summary>
    public int MaximumNumberOfWarnings { get; set; } = 25;

    /// <summary>How many errors are reported before processing is asked to stop. 1000 by default.</summary>
    public int MaximumNumberOfErrors { get; set; } = 1000;

    /// <summary>
    /// The highest character written as it is, when the logger isn't Unicode-aware; others are
    /// followed by their code in hexadecimal. 255 by default.
    /// </summary>
    public int MaxOrdinaryCharacter { get; set; } = 255;

    /// <summary>
    /// The detail of the stack trace written after a dynamic error: 0 for none, 1 for the
    /// templates and functions being run, 2 to add the values of local variables (Saxon-EE
    /// only, so the same as 1 here). 2 by default.
    /// </summary>
    public int StackTraceDetail { get; set; } = 2;

    /// <summary>Whether messages start with the error code; true by default.</summary>
    public bool OutputErrorCodes { get; set; } = true;

    /// <summary>The number of errors reported so far.</summary>
    public int NumberOfErrors { get; private set; }

    /// <summary>The number of warnings written so far.</summary>
    public int NumberOfWarnings => _warningCount;

    /// <summary>Whether warnings are still being written.</summary>
    public bool IsReportingWarnings => _warningCount < MaximumNumberOfWarnings;

    /// <summary>The first error or warning reported, or null.</summary>
    public IXmlProcessingError? FirstError { get; private set; }

    /// <summary>The latest error or warning reported, or null.</summary>
    public IXmlProcessingError? LatestError { get; private set; }

    /// <summary>Stops warnings with a code (an EQName, or a local name in the standard error namespace) from being written.</summary>
    public void SuppressWarning(string code)
    {
        _suppressedWarnings ??= [];
        _suppressedWarnings.Add(code.StartsWith("Q{", StringComparison.Ordinal)
            ? StructuredQName.FromEQName40(code)
            : new StructuredQName("err", NamespaceUri.Err, code));
    }

    /// <summary>Whether warnings with this code are suppressed.</summary>
    public bool IsSuppressedWarning(StructuredQName errorCode) =>
        _suppressedWarnings is not null && _suppressedWarnings.Contains(errorCode);

    /// <inheritdoc/>
    public void Report(IXmlProcessingError processingError)
    {
        FirstError ??= processingError;
        if (!ReferenceEquals(processingError, LatestError))
        {
            LatestError = processingError;
            if (processingError.IsWarning)
            {
                if (processingError.ErrorCode is null || !IsSuppressedWarning(processingError.ErrorCode))
                {
                    ReportWarning(processingError);
                }
            }
            else
            {
                ReportError(processingError);
            }
        }
    }

    /// <summary>Writes a warning (Java <c>warning</c>), unless the same one was written already.</summary>
    protected virtual void ReportWarning(IXmlProcessingError warning)
    {
        var message = ConstructMessage(warning, "", "Warning ");
        if (!_warningsIssued.Contains(message))
        {
            if (_warningCount > MaximumNumberOfWarnings)
            {
                if (_warningCount == MaximumNumberOfWarnings + 1)
                {
                    Logger.LogInfo("No more warnings will be displayed");
                }
            }
            else
            {
                Logger.LogWarning(message);
            }
            _warningCount++;
            _warningsIssued.Add(message);
        }
    }

    /// <summary>Writes an error (Java <c>error</c>).</summary>
    protected virtual void ReportError(IXmlProcessingError processingError)
    {
        var error = processingError;
        if (NumberOfErrors++ > MaximumNumberOfErrors)
        {
            error.TerminationMessage = "Too many errors reported";
        }
        var langText = error.HostLanguage switch
        {
            HostLanguage.XQUERY => "in query ",
            HostLanguage.XPATH => "in expression ",
            HostLanguage.XML_SCHEMA => "in schema ",
            HostLanguage.XSLT_PATTERN => "in pattern ",
            _ => "",
        };
        var kind = error.IsTypeError ? "Type error " : error.IsStaticError ? "Static error " : "Error ";
        Logger.LogError(ConstructMessage(error, langText, kind));
        if (error is XmlProcessingException { XPathException.XPathContext: { } context } && context is not EarlyEvaluationContext)
        {
            OutputStackTrace(Logger, context);
        }
    }

    /// <summary>The message written for an error: a line saying where it is, then the message.</summary>
    public string ConstructMessage(IXmlProcessingError error, string langText, string kind) =>
        ConstructFirstLine(error, langText, kind) + "\n  " + ConstructSecondLine(error);

    /// <summary>The first line of the message: what kind of error, and where.</summary>
    public static string ConstructFirstLine(IXmlProcessingError error, string langText, string kind)
    {
        var locator = error.Location;
        if (locator is AttributeLocation)
        {
            return kind + langText + GetLocationMessageText(locator);
        }
        if (locator is XPathParser.NestedLocation nestedLoc)
        {
            var outerLoc = nestedLoc.ContainingLocation;
            var line = nestedLoc.LocalLineNumber + 1;
            // The Java's nested columns count from 0; the port's for an expression that stands
            // alone count from 1 already (SAXON-BUGS.md 25).
            var column = nestedLoc.ColumnNumber + (nestedLoc.CountsColumnsFromOne ? 0 : 1);
            var lineInfo = line <= 1 ? "" : "on line " + Str(line) + ' ';
            var columnInfo = column <= 1 ? "" : "at " + (line <= 1 ? "char " : "column ") + Str(column) + ' ';
            var extraContext = FormatExtraContext(error, nestedLoc.NearbyText);
            if (outerLoc is AttributeLocation)
            {
                return kind + lineInfo + extraContext + columnInfo + langText + GetLocationMessageText(outerLoc);
            }
            var innerLoc = lineInfo + columnInfo;
            if (outerLoc.LineNumber > 1)
            {
                innerLoc += "(" + langText + "on line " + Str(outerLoc.LineNumber) + ") ";
            }
            if (outerLoc.SystemId is not null)
            {
                innerLoc += "of " + outerLoc.SystemId + " ";
            }
            return kind + extraContext + innerLoc;
        }
        return kind + GetLocationMessageText(locator);
    }

    /// <summary>Text saying what was being evaluated, or the text near the error.</summary>
    public static string FormatExtraContext(IXmlProcessingError error, string? nearBy)
    {
        var failingExpression = error.FailingExpression;
        if (failingExpression is not null)
        {
            return failingExpression.IsCallOn<Functions.Error>()
                ? "signaled by call to error() "
                : "evaluating (" + failingExpression.ToShortString() + ") ";
        }
        if (!string.IsNullOrEmpty(nearBy))
        {
            return (nearBy!.StartsWith("...", StringComparison.Ordinal) ? "near" : "in") + ' ' + Err.Wrap(nearBy) + " ";
        }
        return "";
    }

    /// <summary>The second line of the message: the error code and message, word-wrapped.</summary>
    public string ConstructSecondLine(IXmlProcessingError error) => ExpandSpecialCharacters(WordWrap(GetExpandedMessage(error)));

    /// <summary>The error code and message, with the messages of any underlying exceptions.</summary>
    public string GetExpandedMessage(IXmlProcessingError error)
    {
        var preamble = FormatErrorCode(error);
        if (preamble.Length != 0)
        {
            preamble += " ";
        }
        return FormatNestedMessages(error, preamble + error.Message);
    }

    /// <summary>A message followed by the messages of the exceptions that caused it.</summary>
    public static string FormatNestedMessages(IXmlProcessingError error, string message)
    {
        if (error.Cause is null)
        {
            return message;
        }
        var sb = new StringBuilder(message);
        var e = error.Cause;
        while (e is not null)
        {
            if (!message.Contains(e.Message))
            {
                sb.Append(". Caused by ").Append(e.GetType().FullName);
            }
            var next = e.Message;
            if (!sb.ToString().Contains(next))
            {
                sb.Append(": ").Append(next);
            }
            e = e.InnerException;
        }
        return sb.ToString();
    }

    /// <summary>The error code followed by a space: the local name for a standard code, otherwise the EQName.</summary>
    public string FormatErrorCode(IXmlProcessingError error)
    {
        if (OutputErrorCodes && error.ErrorCode is { } code)
        {
            return (code.NamespaceUri == NamespaceUri.Err ? code.LocalPart : code.DisplayName) + " ";
        }
        return "";
    }

    /// <summary>
    /// A message with each character above <see cref="MaxOrdinaryCharacter"/> followed by its
    /// code, unless the logger is Unicode-aware.
    /// </summary>
    public string ExpandSpecialCharacters(string input) =>
        Logger.IsUnicodeAware ? input : ExpandSpecialCharacters(input, MaxOrdinaryCharacter);

    /// <summary>
    /// Writes the stack trace after a dynamic error, with the detail of
    /// <see cref="StackTraceDetail"/>. Can be overridden.
    /// </summary>
    /// <param name="output">Where the trace is written.</param>
    /// <param name="context">The dynamic context of the error.</param>
    protected virtual void OutputStackTrace(Logger output, IXPathContext context) =>
        LogStackTrace(context, output, StackTraceDetail);

    private static string Str(int i) => i.ToString(CultureInfo.InvariantCulture);
}
