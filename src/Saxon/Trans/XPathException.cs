// Ported from net/sf/saxon/trans/XPathException.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Api;
using Sagain.Expr;
using Sagain.Om;

namespace Sagain.Trans;

/// <summary>
/// An error found while compiling or running XPath, XQuery or XSLT, with its error code
/// (<c>err:XPTY0004</c> and so on).
/// </summary>
/// <remarks>
/// Java's <c>UncheckedXPathException</c>, which wraps an <c>XPathException</c> so it can pass
/// through methods that can't throw checked exceptions, isn't ported: .NET has no checked
/// exceptions, so the port throws the <see cref="XPathException"/> itself
/// (ARCHITECTURE.md, "Differences"). JAXP's <c>TransformerException.getLocator()</c> is
/// <see cref="Location"/>.
/// </remarks>
internal class XPathException : Exception
{
    private bool _isStaticError;
    private bool _isSyntaxError;

    /// <summary>An error with a message and no error code.</summary>
    public XPathException(string message)
        : base(message)
    {
    }

    /// <summary>An error caused by another exception, with its message.</summary>
    public XPathException(Exception innerException)
        : base(innerException?.Message, innerException)
    {
    }

    /// <summary>An error with a message, caused by another exception.</summary>
    public XPathException(string message, Exception innerException)
        : base(message, innerException)
    {
    }

    /// <summary>An error with a message and an error code in the <c>err</c> namespace (null for none).</summary>
    public XPathException(string message, string? errorCode)
        : base(message)
    {
        SetErrorCode(errorCode);
    }

    /// <summary>An error with a message, an error code, and where it happened.</summary>
    public XPathException(string message, string? errorCode, ILocation? location)
        : this(message, errorCode)
    {
        SetLocation(location);
    }

    /// <summary>An error with a message, an error code, and the dynamic context it happened in.</summary>
    public XPathException(string message, string? errorCode, IXPathContext? context)
        : this(message, errorCode)
    {
        XPathContext = context;
    }

    /// <summary>Where the error happened, or null if not known (Java <c>getLocator()</c>).</summary>
    public ILocation? Location { get; private set; }

    /// <summary>The dynamic context the error happened in, or null.</summary>
    public IXPathContext? XPathContext { get; set; }

    /// <summary>The expression that failed, or null.</summary>
    public Expression? FailingExpression { get; private set; }

    /// <summary>Sets where the error happened (a saved copy of the location); null is ignored.</summary>
    public void SetLocation(ILocation? location)
    {
        if (location is not null)
        {
            Location = location.SaveLocation();
        }
    }

    /// <summary>This error, with where it happened.</summary>
    public XPathException WithLocation(ILocation? location)
    {
        SetLocation(location);
        return this;
    }

    /// <summary>This error, with the dynamic context it happened in.</summary>
    public XPathException WithXPathContext(IXPathContext? context)
    {
        XPathContext = context;
        return this;
    }

    /// <summary>This error, with the expression that failed (and its location, if the error has none).</summary>
    public XPathException WithFailingExpression(Expression? failingExpression)
    {
        if (failingExpression is not null)
        {
            FailingExpression = failingExpression;
            MaybeSetLocation(failingExpression.Location);
        }
        return this;
    }

    /// <summary>This error, with the expression that failed if it hasn't one already.</summary>
    public XPathException MaybeWithFailingExpression(Expression? failingExpression)
    {
        if (failingExpression is not null)
        {
            FailingExpression ??= failingExpression;
            MaybeSetLocation(failingExpression.Location);
        }
        return this;
    }

    /// <summary>
    /// Sets where the error happened if it isn't known yet, or if only the module is known
    /// and it's the same module.
    /// </summary>
    public void MaybeSetLocation(ILocation? here)
    {
        if (here is null)
        {
            return;
        }
        if (Location is null)
        {
            Location = here.SaveLocation();
        }
        else if (Location.LineNumber == -1
                 && !(Location.SystemId is not null && here.SystemId is not null && Location.SystemId != here.SystemId))
        {
            Location = here.SaveLocation();
        }
    }

    /// <summary>This error, with <see cref="MaybeSetLocation"/> applied.</summary>
    public XPathException MaybeWithLocation(ILocation? here)
    {
        MaybeSetLocation(here);
        return this;
    }

    /// <summary>Sets the dynamic context if it isn't known yet.</summary>
    public void MaybeSetContext(IXPathContext? context) => XPathContext ??= context;

    /// <summary>This error, with <see cref="MaybeSetContext"/> applied.</summary>
    public XPathException MaybeWithContext(IXPathContext? context)
    {
        XPathContext ??= context;
        return this;
    }

    /// <summary>An error with no message (for .NET's exception conventions).</summary>
    public XPathException()
    {
    }

    /// <summary>
    /// A copy of this error with a different message, keeping its error code, flags and host
    /// language.
    /// </summary>
    public XPathException WithMessage(string message) =>
        new(message)
        {
            ErrorCodeQName = ErrorCodeQName,
            IsSyntaxError = IsSyntaxError,
            IsTypeError = IsTypeError,
            HostLanguage = HostLanguage,
            Location = Location,
            XPathContext = XPathContext,
        };

    /// <summary>Whether this is a static error (found while compiling).</summary>
    public bool IsStaticError
    {
        get => _isStaticError;
        set => _isStaticError = value;
    }

    /// <summary>Marks this as a static error, and returns it.</summary>
    public XPathException AsStaticError()
    {
        IsStaticError = true;
        return this;
    }

    /// <summary>Whether this is a syntax error; setting it true makes it a static error too.</summary>
    public bool IsSyntaxError
    {
        get => _isSyntaxError;
        set
        {
            if (value)
            {
                _isStaticError = true;
            }
            _isSyntaxError = value;
        }
    }

    /// <summary>Whether this is a type error.</summary>
    public bool IsTypeError { get; set; }

    /// <summary>Marks this as a type error, and returns it.</summary>
    public XPathException AsTypeError()
    {
        IsTypeError = true;
        return this;
    }

    /// <summary>Marks this as a type error or not, and returns it.</summary>
    public XPathException AsTypeErrorIf(bool condition)
    {
        IsTypeError = condition;
        return this;
    }

    /// <summary>Whether this is an error in a global variable's evaluation.</summary>
    public bool IsGlobalError { get; set; }

    /// <summary>The language the error was found in ("XPath", "XSLT", "XQuery"), or null if not known.</summary>
    public string? HostLanguage { get; set; }

    /// <summary>
    /// Sets the language the error was found in, by its Java name (<c>XSLT</c>, <c>XQUERY</c>,
    /// <c>XPATH</c>, …); <see cref="Sagain.Api.HostLanguage.UNKNOWN"/> clears it.
    /// </summary>
    public void SetHostLanguage(Sagain.Api.HostLanguage language) =>
        HostLanguage = language switch
        {
            Sagain.Api.HostLanguage.XSLT => "XSLT",
            Sagain.Api.HostLanguage.XQUERY => "XQUERY",
            Sagain.Api.HostLanguage.XML_SCHEMA => "XML_SCHEMA",
            Sagain.Api.HostLanguage.XPATH => "XPATH",
            Sagain.Api.HostLanguage.XSLT_PATTERN => "XSLT_PATTERN",
            _ => null,
        };

    /// <summary>Sets the error code, a local name in the <c>err</c> namespace (null leaves it as it is).</summary>
    public void SetErrorCode(string? code)
    {
        if (code is not null)
        {
            ErrorCodeQName = new StructuredQName("err", NamespaceUri.Err, code);
        }
    }

    /// <summary>Sets the error code (a local name in the <c>err</c> namespace), and returns this error.</summary>
    public XPathException WithErrorCode(string? code)
    {
        SetErrorCode(code);
        return this;
    }

    /// <summary>Sets the error code, and returns this error.</summary>
    public XPathException WithErrorCode(StructuredQName? code)
    {
        ErrorCodeQName = code;
        return this;
    }

    /// <summary>Changes the error code if it's <paramref name="oldCode"/>, and returns this error.</summary>
    public XPathException ReplacingErrorCode(string oldCode, string newCode)
    {
        if (HasErrorCode(oldCode))
        {
            SetErrorCode(newCode);
        }
        return this;
    }

    /// <summary>Sets the error code if there isn't one already.</summary>
    public void MaybeSetErrorCode(string? code)
    {
        if (ErrorCodeQName is null && code is not null)
        {
            ErrorCodeQName = new StructuredQName("err", NamespaceUri.Err, code);
        }
    }

    /// <summary>
    /// An <see cref="XPathException"/> for an exception of another kind: the exception itself if
    /// it is one, else its inner exception if that is one, else a new one wrapping it.
    /// </summary>
    /// <remarks>
    /// The Java's case for a JAXP <c>TransformerException</c>, which copies its locator, isn't
    /// needed: .NET has no such exception.
    /// </remarks>
    /// <param name="err">The exception.</param>
    /// <returns>The <see cref="XPathException"/>.</returns>
    public static XPathException MakeXPathException(Exception err)
    {
        if (err is null)
        {
            throw new ArgumentNullException(nameof(err));
        }
        return err switch
        {
            XPathException xe => xe,
            { InnerException: XPathException inner } => inner,
            _ => new XPathException(err),
        };
    }

    /// <summary>The exception for an error reported as an <see cref="Sagain.Api.IXmlProcessingError"/>:
    /// the exception it wraps, or a new one with its message, location and code.</summary>
    /// <param name="error">The error.</param>
    /// <returns>The exception.</returns>
    public static XPathException FromXmlProcessingError(Sagain.Api.IXmlProcessingError error)
    {
        if (error is null)
        {
            throw new ArgumentNullException(nameof(error));
        }
        if (error is XmlProcessingException xpe)
        {
            return xpe.XPathException;
        }
        var e = new XPathException(error.Message);
        e.SetLocation(error.Location);
        e.SetHostLanguage(error.HostLanguage);
        e.IsStaticError = error.IsStaticError;
        e.IsTypeError = error.IsTypeError;
        if (error.ErrorCode is { } code)
        {
            e.ErrorCodeQName = code;
        }
        return e;
    }

    /// <summary>Sets the error code if there isn't one already, and returns this error.</summary>
    public XPathException MaybeWithErrorCode(string? code)
    {
        MaybeSetErrorCode(code);
        return this;
    }

    /// <summary>The error code, or null if there is none.</summary>
    public StructuredQName? ErrorCodeQName { get; set; }

    /// <summary>
    /// The error code for display: its local part if it's in the <c>err</c> namespace, its
    /// EQName otherwise, or "no_error_code".
    /// </summary>
    public string ShowErrorCode()
    {
        if (ErrorCodeQName is null)
        {
            return "no_error_code";
        }
        return ErrorCodeQName.HasUri(NamespaceUri.Err) ? ErrorCodeQName.LocalPart : ErrorCodeQName.EQName;
    }

    /// <summary>Whether the error code is in the <c>err</c> namespace and is one of these local names.</summary>
    public bool HasErrorCode(params string[] codes)
    {
        if (codes is null)
        {
            throw new ArgumentNullException(nameof(codes));
        }
        if (HasStandardErrorCode)
        {
            foreach (var code in codes)
            {
                if (ErrorCodeQName!.LocalPart == code)
                {
                    return true;
                }
            }
        }
        return false;
    }

    /// <summary>Whether the error code is in the <c>err</c> namespace.</summary>
    public bool HasStandardErrorCode => ErrorCodeQName is not null && ErrorCodeQName.HasUri(NamespaceUri.Err);

    /// <summary>The value given to <c>fn:error()</c>, if any.</summary>
    public ISequence? ErrorObject { get; set; }

    /// <summary>Whether the error has been reported to the error listener already.</summary>
    public bool HasBeenReported { get; set; }

    /// <summary>
    /// Whether the error can be reported while compiling, even though it's a dynamic error: a
    /// static or type error, or one of a few XSLT errors.
    /// </summary>
    public bool IsReportableStatically
    {
        get
        {
            if (IsStaticError || IsTypeError)
            {
                return true;
            }
            var err = ErrorCodeQName;
            if (err is not null && err.HasUri(NamespaceUri.Err))
            {
                return err.LocalPart is "XTDE1260" or "XTDE1280" or "XTDE1390" or "XTDE1400"
                    or "XTDE1428" or "XTDE1440" or "XTDE1460";
            }
            return false;
        }
    }

    /// <summary>A circularity in the definitions of variables, functions or the like.</summary>
    public class Circularity : XPathException
    {
        /// <summary>An error with a message.</summary>
        public Circularity(string message)
            : base(message)
        {
        }

        /// <summary>An error with no message (for .NET's exception conventions).</summary>
        public Circularity()
        {
        }

        /// <summary>An error with a message and a cause (for .NET's exception conventions).</summary>
        public Circularity(string message, Exception innerException)
            : base(message, innerException)
        {
        }
    }

    /// <summary>Too many nested function calls, which may be due to infinite recursion.</summary>
    public class StackOverflow : XPathException
    {
        /// <summary>An error with a message, an error code and a location.</summary>
        /// <param name="message">The message.</param>
        /// <param name="errorCode">The error code.</param>
        /// <param name="location">Where the error happened.</param>
        public StackOverflow(string message, string? errorCode, ILocation? location)
            : base(message, errorCode, location)
        {
        }

        /// <summary>An error with a message.</summary>
        /// <param name="message">The message.</param>
        public StackOverflow(string message)
            : base(message)
        {
        }

        /// <summary>An error with no message (for .NET's exception conventions).</summary>
        public StackOverflow()
        {
        }

        /// <summary>An error with a message and a cause (for .NET's exception conventions).</summary>
        /// <param name="message">The message.</param>
        /// <param name="innerException">The cause.</param>
        public StackOverflow(string message, Exception innerException)
            : base(message, innerException)
        {
        }
    }
}
