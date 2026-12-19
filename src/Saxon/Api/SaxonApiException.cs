// Ported from net/sf/saxon/s9api/SaxonApiException.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr.Instruct;
using Sagain.Trans;

namespace Sagain.Api;

/// <summary>
/// An error reported by the API: its <see cref="Exception.InnerException"/> is the underlying
/// error, usually an <see cref="XPathException"/>, whose message it takes.
/// </summary>
[Serializable]
#pragma warning disable CA1032 // The constructors are the Java's
public class SaxonApiException : Exception
#pragma warning restore CA1032
{
    /// <summary>Wraps an underlying error.</summary>
    /// <param name="cause">The error.</param>
    public SaxonApiException(Exception cause)
        : base(null, cause ?? throw new ArgumentNullException(nameof(cause)))
    {
    }

    /// <summary>Makes an error with a message.</summary>
    /// <param name="message">The message.</param>
    public SaxonApiException(string message)
        : base(null, new XPathException(message))
    {
    }

    /// <summary>Makes an error with a message and an underlying cause.</summary>
    /// <param name="message">The message.</param>
    /// <param name="cause">The cause.</param>
    public SaxonApiException(string message, Exception cause)
        : base(null, new XPathException(message, cause))
    {
    }

    /// <summary>The underlying error's message.</summary>
    public override string Message => InnerException!.Message;

    /// <summary>The error code, or null if there is none.</summary>
    public QName? ErrorCode =>
        InnerException is XPathException { ErrorCodeQName: { } code } ? new QName(code) : null;

    /// <summary>The line number where the error happened, or -1 if it isn't known.</summary>
    public int LineNumber =>
        InnerException is XPathException xe ? xe.Location?.LineNumber ?? -1 : -1;

    /// <summary>The column number where the error happened, or -1 if it isn't known.</summary>
    public int ColumnNumber =>
        InnerException is XPathException xe ? xe.Location?.ColumnNumber ?? -1 : -1;

    /// <summary>The URI of the module where the error happened, or null if it isn't known.</summary>
    public string? SystemId => InnerException is XPathException xe ? xe.Location?.SystemId : null;

    /// <summary>The URI of the module where the error happened, or null if it isn't known: <see cref="SystemId"/>.</summary>
    public string? ModuleUri => SystemId;

    /// <summary>The underlying error's own message (<see cref="Message"/>).</summary>
    public string InnerMessage => InnerException!.Message;

    /// <summary>The underlying error, if it's an <see cref="XPathException"/>.</summary>
    internal XPathException? UnderlyingException => InnerException as XPathException;

    /// <summary>Whether the error is a type error.</summary>
    public bool IsTypeError => InnerException is XPathException { IsTypeError: true };

    /// <summary>Whether this is a warning, not an error (false unless set).</summary>
    public bool IsWarning { get; set; }

    /// <summary>
    /// The message of an <c>xsl:message terminate="yes"</c> (or <c>xsl:assert</c>) that ended
    /// the transformation, or null.
    /// </summary>
    public Message? TerminatingXsltMessage => (InnerException as TerminationException)?.FinalMessage;
}
