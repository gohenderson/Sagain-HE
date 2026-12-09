// Ported from net/sf/saxon/lib/StandardErrorReporter.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Globalization;
using System.Text;
using Saxon.Api;
using Saxon.Expr.Instruct;
using Saxon.Expr.Parser;
using Saxon.Om;
using Saxon.Trans;
using Saxon.Tree;
using Saxon.Tree.Util;

namespace Saxon.Lib;

/// <summary>
/// The default error reporter: writes errors and warnings to a <see cref="Logger"/>, in the
/// form Saxon uses on the command line. (Java <c>StandardErrorReporter</c>, with the parts of
/// <c>StandardDiagnostics</c> it needs.)
/// </summary>
/// <remarks>
/// Not ported yet: the stack trace written after a dynamic error, and the descriptions of
/// locations that are instructions or components (a location's line, column and module are
/// written for those).
/// </remarks>
public class StandardErrorReporter : IErrorReporter
{
    private const int MaxMessageLength = 2000;
    private const int MaxMessageLineLength = 100;
    private const int MinMessageLineLength = 10;
    private const int TargetMessageLineLength = 90;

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
            HostLanguage.XQuery => "in query ",
            HostLanguage.XPath => "in expression ",
            HostLanguage.XmlSchema => "in schema ",
            HostLanguage.XsltPattern => "in pattern ",
            _ => "",
        };
        var kind = error.IsTypeError ? "Type error " : error.IsStaticError ? "Static error " : "Error ";
        Logger.LogError(ConstructMessage(error, langText, kind));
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
            var column = nestedLoc.ColumnNumber + 1;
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
    public string ExpandSpecialCharacters(string input)
    {
        if (Logger.IsUnicodeAware || MaxOrdinaryCharacter >= 0x10FFFF)
        {
            return input;
        }
        var sb = new StringBuilder(input.Length * 2);
        for (var i = 0; i < input.Length; i++)
        {
            var ch = char.ConvertToUtf32(input, i);
            if (ch > 0xFFFF)
            {
                i++;
            }
            sb.Append(char.ConvertFromUtf32(ch));
            if (ch > MaxOrdinaryCharacter)
            {
                sb.Append("[x").Append(ch.ToString("x", CultureInfo.InvariantCulture)).Append(']');
            }
        }
        return sb.ToString();
    }

    /// <summary>Breaks a message into lines of about 90 characters, indenting the lines after the first.</summary>
    public static string WordWrap(string message)
    {
        if (message.Length > MaxMessageLength)
        {
            message = message.Substring(0, MaxMessageLength);
        }
        var nl = message.IndexOf('\n');
        if (nl < 0)
        {
            nl = message.Length;
        }
        if (nl > MaxMessageLineLength)
        {
            var i = TargetMessageLineLength;
            while (message[i] != ' ' && i > 0)
            {
                i--;
            }
            return i > MinMessageLineLength ? message.Substring(0, i) + "\n  " + WordWrap(message.Substring(i + 1)) : message;
        }
        return nl < message.Length ? message.Substring(0, nl) + '\n' + WordWrap(message.Substring(nl + 1)) : message;
    }

    /// <summary>
    /// Text saying where something is: the element and attribute, or the node, then the line,
    /// column and module. (Java <c>StandardDiagnostics.getLocationMessageText</c>.)
    /// </summary>
    public static string GetLocationMessageText(ILocation? loc)
    {
        var locMessage = "";
        string? nodeMessage = null;
        INodeInfo? node = null;
        loc ??= Loc.None;
        if (loc is XPathParser.NestedLocation nested)
        {
            loc = nested.ContainingLocation;
        }
        if (loc is AttributeLocation saLoc)
        {
            nodeMessage = "in " + saLoc.ElementName?.DisplayName + "/@" + saLoc.AttributeName + ' ';
        }
        else if (loc is INodeInfo n)
        {
            node = n;
            nodeMessage = "at " + node.DisplayName + ' ';
        }
        else if (loc is Actor actor)
        {
            var kind = actor switch
            {
                UserFunction => "function",
                NamedTemplate => "template",
                GlobalParam => "parameter",
                GlobalVariable => "variable",
                _ => "procedure",
            };
            nodeMessage = "at " + kind + " ";
            var name = actor.ComponentName;
            if (name is not null)
            {
                var text = name.ToString();
                nodeMessage += (text == "xsl:unnamed" ? "(unnamed)" : text) + " ";
            }
        }
        var lineNumber = loc.LineNumber;
        var containsLineNumber = lineNumber > 0;
        if (node is not null && !containsLineNumber)
        {
            nodeMessage = "at " + Navigator.GetPath(node) + ' ';
        }
        if (nodeMessage is not null)
        {
            locMessage += nodeMessage;
        }
        if (containsLineNumber)
        {
            locMessage += "on line " + Str(lineNumber) + ' ';
            if (loc.ColumnNumber != -1)
            {
                locMessage += "column " + Str(loc.ColumnNumber) + ' ';
            }
        }
        var systemId = loc.SystemId;
        if (!string.IsNullOrEmpty(systemId))
        {
            locMessage += (containsLineNumber ? "of " : "in ") + AbbreviateLocationUri(systemId) + ':';
        }
        return locMessage;
    }

    /// <summary>The last segment of a URI's path, or "*unknown*" for null.</summary>
    public static string AbbreviateLocationUri(string? uri)
    {
        if (uri is null)
        {
            return "*unknown*";
        }
        var slash = uri.LastIndexOf('/');
        return slash >= 0 && slash < uri.Length - 1 ? uri.Substring(slash + 1) : uri;
    }

    private static string Str(int i) => i.ToString(CultureInfo.InvariantCulture);
}
