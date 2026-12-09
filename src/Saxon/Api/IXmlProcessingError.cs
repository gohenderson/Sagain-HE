// Ported from net/sf/saxon/s9api/XmlProcessingError.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Expr;
using Saxon.Om;

namespace Saxon.Api;

/// <summary>
/// An error or warning found while processing XML: compiling a stylesheet or query, or running
/// one. (Java <c>XmlProcessingError</c>.)
/// </summary>
/// <remarks>The error code is a <see cref="StructuredQName"/>, where the Java's is an s9api
/// <c>QName</c>, which isn't ported yet.</remarks>
public interface IXmlProcessingError
{
    /// <summary>The language being processed when the error happened.</summary>
    HostLanguage HostLanguage { get; }

    /// <summary>Whether this is a static error.</summary>
    bool IsStaticError { get; }

    /// <summary>Whether this is a type error.</summary>
    bool IsTypeError { get; }

    /// <summary>The error code, or null.</summary>
    StructuredQName? ErrorCode { get; }

    /// <summary>The message.</summary>
    string Message { get; }

    /// <summary>Where the error happened; <see cref="Expr.Parser.Loc.None"/> if not known.</summary>
    ILocation Location { get; }

    /// <summary>The URI of the module where the error happened, or null.</summary>
    string? ModuleUri { get; }

    /// <summary>The expression that failed, or null.</summary>
    Expression? FailingExpression { get; }

    /// <summary>Whether this is a warning rather than an error.</summary>
    bool IsWarning { get; }

    /// <summary>A path to the node where the error happened, or null.</summary>
    string? Path { get; }

    /// <summary>The underlying exception, or null.</summary>
    Exception? Cause { get; }

    /// <summary>A warning with the same details.</summary>
    IXmlProcessingError AsWarning();

    /// <summary>
    /// A message that, set by an error reporter, makes the processing stop with this message.
    /// </summary>
    string? TerminationMessage { get; set; }

    /// <summary>Whether the error has been reported already.</summary>
    bool IsAlreadyReported { get; set; }
}
