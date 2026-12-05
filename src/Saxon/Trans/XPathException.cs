// Ported from net/sf/saxon/trans/XPathException.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Om;

namespace Saxon.Trans;

/// <summary>
/// An error found while compiling or running XPath, XQuery or XSLT, with its error code
/// (<c>err:XPTY0004</c> and so on).
/// </summary>
/// <remarks>
/// Java's <c>UncheckedXPathException</c>, which wraps an <c>XPathException</c> so it can pass
/// through methods that can't throw checked exceptions, isn't ported: .NET has no checked
/// exceptions, so the port throws the <see cref="XPathException"/> itself
/// (ARCHITECTURE.md, "Differences"). Not yet ported: the location, the dynamic context and
/// the failing expression (<c>s9api</c>, <c>expr</c>), and <c>makeXPathException</c> and
/// <c>fromXmlProcessingError</c>.
/// </remarks>
public class XPathException : Exception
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
}
