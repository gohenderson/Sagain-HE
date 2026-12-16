// Ported from net/sf/saxon/trans/XmlProcessingIncident.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Api;
using Sagain.Expr;
using Sagain.Expr.Parser;
using Sagain.Lib;
using Sagain.Om;
using Sagain.Str;
using Sagain.Tree.Util;
using NamespaceConstant = Sagain.Lib.NamespaceConstant;

namespace Sagain.Trans;

/// <summary>
/// An error or warning found while processing XML, made from its details rather than from an
/// exception. (Java <c>XmlProcessingIncident</c>.)
/// </summary>
/// <remarks>The Java's constructor from a JAXP <c>TransformerException</c> isn't ported.</remarks>
internal class XmlProcessingIncident : IXmlProcessingError
{
    private string? _errorCode;
    private ILocation? _locator;

    /// <summary>An error with a message, error code and location.</summary>
    /// <exception cref="ArgumentNullException">Any of them is null.</exception>
    public XmlProcessingIncident(string message, string errorCode, ILocation location)
    {
        Message = message ?? throw new ArgumentNullException(nameof(message));
        SetErrorCodeAsEQName(errorCode ?? throw new ArgumentNullException(nameof(errorCode)));
        _locator = location ?? throw new ArgumentNullException(nameof(location));
    }

    /// <summary>An error with a message only.</summary>
    public XmlProcessingIncident(string message)
    {
        Message = message;
    }

    /// <summary>An error with a message and error code.</summary>
    public XmlProcessingIncident(string message, string errorCode)
    {
        Message = message;
        SetErrorCodeAsEQName(errorCode);
    }

    /// <inheritdoc/>
    public bool IsWarning { get; set; }

    /// <summary>Makes this a warning, and returns it.</summary>
    public XmlProcessingIncident AsWarning()
    {
        IsWarning = true;
        return this;
    }

    IXmlProcessingError IXmlProcessingError.AsWarning() => AsWarning();

    /// <inheritdoc/>
    public string? TerminationMessage { get; set; }

    /// <inheritdoc/>
    public bool IsAlreadyReported { get; set; }

    /// <inheritdoc/>
    public HostLanguage HostLanguage { get; set; } = HostLanguage.UNKNOWN;

    /// <inheritdoc/>
    public bool IsTypeError { get; set; }

    /// <inheritdoc/>
    public bool IsStaticError { get; set; }

    /// <inheritdoc/>
    public StructuredQName? ErrorCode => _errorCode is null ? null : StructuredQName.FromEQName40(_errorCode);

    /// <summary>
    /// Sets the error code: an EQName, or a local name in the standard error namespace. A code
    /// that is neither gives <c>saxon:invalid-error-code</c>.
    /// </summary>
    public void SetErrorCodeAsEQName(string code)
    {
        if (code.StartsWith("Q{", StringComparison.Ordinal))
        {
            _errorCode = code;
        }
        else if (NameChecker.IsValidNCName(StringTool.CodePoints(code)))
        {
            _errorCode = "Q{" + NamespaceConstant.Err + "}" + code;
        }
        else
        {
            _errorCode = "Q{" + NamespaceConstant.Saxon + "}invalid-error-code";
        }
    }

    /// <inheritdoc/>
    public string Message { get; }

    /// <inheritdoc/>
    public string? ModuleUri => Location.SystemId;

    /// <inheritdoc/>
    public Expression? FailingExpression { get; set; }

    /// <summary>Where the error happened; <see cref="Loc.None"/> if not known.</summary>
    public ILocation Location
    {
        get => _locator ?? Loc.None;
        set => _locator = value;
    }

    /// <summary>The line number, or -1.</summary>
    public int LineNumber => Location.LineNumber;

    /// <summary>The column number, or -1.</summary>
    public int ColumnNumber => Location.ColumnNumber;

    /// <summary>The display name of the instruction (the node) where the error happened.</summary>
    /// <exception cref="InvalidCastException">The location isn't a node.</exception>
    public string InstructionName => ((INodeInfo)_locator!).DisplayName;

    /// <summary>A path to the node where the error happened, if the location is a node; otherwise null.</summary>
    public string? Path => _locator is INodeInfo node ? Navigator.GetPath(node) : null;

    /// <inheritdoc/>
    public Exception? Cause { get; set; }

    /// <summary>Sets an error's host language, if it isn't known yet.</summary>
    public static void MaybeSetHostLanguage(IXmlProcessingError error, HostLanguage lang)
    {
        if (error.HostLanguage == HostLanguage.UNKNOWN)
        {
            if (error is XmlProcessingIncident incident)
            {
                incident.HostLanguage = lang;
            }
            else if (error is XmlProcessingException exception)
            {
                exception.XPathException.SetHostLanguage(lang);
            }
        }
    }

    /// <summary>Sets an error's location, if it isn't known yet.</summary>
    public static void MaybeSetLocation(IXmlProcessingError error, ILocation loc)
    {
        if (error.Location is null || ReferenceEquals(error.Location, Loc.None))
        {
            if (error is XmlProcessingIncident incident)
            {
                incident.Location = loc;
            }
            else if (error is XmlProcessingException exception)
            {
                exception.XPathException.SetLocation(loc);
            }
        }
    }
}
