// Ported from net/sf/saxon/trans/XmlProcessingException.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Api;
using Sagain.Expr;
using Sagain.Expr.Instruct;
using Sagain.Expr.Parser;
using Sagain.Om;
using Sagain.Tree;

namespace Sagain.Trans;

/// <summary>
/// An <see cref="IXmlProcessingError"/> made from an <see cref="Trans.XPathException"/>.
/// (Java <c>XmlProcessingException</c>.)
/// </summary>
internal class XmlProcessingException : IXmlProcessingError
{
    /// <summary>An error made from an exception.</summary>
    public XmlProcessingException(XPathException exception)
    {
        XPathException = exception;
    }

    /// <summary>The exception.</summary>
    public XPathException XPathException { get; }

    /// <summary>XSLT if the error is located in an instruction or an attribute of a stylesheet
    /// element, otherwise XPath.</summary>
    public HostLanguage HostLanguage =>
        Location is Instruction or AttributeLocation ? HostLanguage.XSLT : HostLanguage.XPATH;

    /// <inheritdoc/>
    public bool IsStaticError => XPathException.IsStaticError;

    /// <inheritdoc/>
    public bool IsTypeError => XPathException.IsTypeError;

    /// <inheritdoc/>
    public StructuredQName? ErrorCode => XPathException.ErrorCodeQName;

    /// <inheritdoc/>
    public string Message => XPathException.Message;

    /// <inheritdoc/>
    public ILocation Location => XPathException.Location ?? Loc.None;

    /// <inheritdoc/>
    public string? ModuleUri => Location.SystemId;

    /// <inheritdoc/>
    public bool IsWarning { get; set; }

    /// <summary>Always null.</summary>
    public string? Path => null;

    /// <inheritdoc/>
    public Exception? Cause => XPathException.InnerException;

    /// <inheritdoc/>
    public Expression? FailingExpression => XPathException.FailingExpression;

    /// <summary>A warning made from the same exception.</summary>
    public IXmlProcessingError AsWarning() => new XmlProcessingException(XPathException) { IsWarning = true };

    /// <inheritdoc/>
    public string? TerminationMessage { get; set; }

    /// <summary>Whether the exception has been reported already.</summary>
    public bool IsAlreadyReported
    {
        get => XPathException.HasBeenReported;
        set => XPathException.HasBeenReported = value;
    }
}
