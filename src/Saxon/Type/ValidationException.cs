// Ported from net/sf/saxon/type/ValidationException.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Trans;

namespace Saxon.Type;

/// <summary>A value is invalid for its type, or a conversion failed.</summary>
/// <remarks>Not yet ported: the invalid node and its path (<c>om</c>, <c>tree</c>).</remarks>
public class ValidationException : XPathException
{
    private readonly ValidationFailure? _failure;

    /// <summary>An exception caused by another.</summary>
    public ValidationException(Exception innerException)
        : base(innerException)
    {
    }

    /// <summary>An exception with a message, caused by another.</summary>
    public ValidationException(string message, Exception innerException)
        : base(message, innerException)
    {
    }

    /// <summary>An exception with a message.</summary>
    public ValidationException(string message)
        : base(message)
    {
    }

    /// <summary>An exception for a validation failure, with its message and error code.</summary>
    public ValidationException(ValidationFailure failure)
        : base((failure ?? throw new ArgumentNullException(nameof(failure))).Message, failure.ErrorCode, failure.Locator)
    {
        _failure = failure;
    }

    /// <summary>An exception with no message (for .NET's exception conventions).</summary>
    public ValidationException()
    {
    }

    /// <summary>The message: the failure's, if there is one.</summary>
    public override string Message => _failure is not null ? _failure.Message : base.Message;

    /// <summary>The failure: the one this was made from, or a new one with this message and error code.</summary>
    public ValidationFailure ValidationFailure
    {
        get
        {
            if (_failure is not null)
            {
                return _failure;
            }
            var failure = new ValidationFailure(Message) { ErrorCodeQName = ErrorCodeQName };
            failure.SetLocator(Location);
            return failure;
        }
    }

    /// <summary>"ValidationException: " and the message, as in the Java.</summary>
    public override string ToString() => "ValidationException: " + Message;
}
