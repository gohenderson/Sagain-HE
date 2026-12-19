// Ported from net/sf/saxon/type/ValidationFailure.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Diagnostics.CodeAnalysis;
using System.Text;
using Sagain.Api;
using Sagain.Expr.Parser;
using Sagain.Om;
using Sagain.Trans;
using Sagain.Value;

namespace Sagain.Type;

/// <summary>
/// A failed validation or conversion, returned instead of thrown (making an exception is
/// expensive, and a failure is often expected, as in <c>castable as</c>). Call
/// <see cref="MakeException"/> to throw it.
/// </summary>
/// <remarks>
/// Not ported yet: the invalid node, offending nodes and paths, and the <c>Invalidity</c>
/// interface (schema validation reports them: Saxon-EE). The failure is its own location, as in the Java, so an
/// exception made from it has the failure's location.
/// </remarks>
internal class ValidationFailure : IConversionResult, ILocation
{
    private ValidationException? _exception;
    private bool _errorHasBeenReported;
    private string? _constraintName;
    private string? _clause;

    /// <summary>A failure with a message and the error code FORG0001.</summary>
    public ValidationFailure(string message)
    {
        Message = message;
        SetErrorCode("FORG0001");
    }

    /// <summary>A failure with a message and an error code in the <c>err</c> namespace (null for none).</summary>
    public ValidationFailure(string message, string? errorCode)
    {
        Message = message;
        SetErrorCode(errorCode);
    }

    /// <summary>A failure from an exception, keeping its message, error code and location.</summary>
    public static ValidationFailure FromException(Exception exception)
    {
        if (exception is null)
        {
            throw new ArgumentNullException(nameof(exception));
        }
        if (exception is ValidationException ve)
        {
            return ve.ValidationFailure;
        }
        if (exception is XPathException xe)
        {
            var failure = new ValidationFailure(exception.Message);
            if (xe.ErrorCodeQName is null)
            {
                failure.SetErrorCode("FORG0001");
            }
            else
            {
                failure.ErrorCodeQName = xe.ErrorCodeQName;
            }
            failure.SetLocator(xe.Location);
            return failure;
        }
        return new ValidationFailure(exception.Message);
    }

    /// <summary>Sets the reference to the XML Schema constraint that was broken.</summary>
    public void SetConstraintReference(int schemaPart, string constraintName, string clause)
    {
        SchemaPart = schemaPart;
        _constraintName = constraintName;
        _clause = clause;
    }

    /// <summary>Copies another failure's constraint reference.</summary>
    public void SetConstraintReference(ValidationFailure e)
    {
        if (e is null)
        {
            throw new ArgumentNullException(nameof(e));
        }
        SchemaPart = e.SchemaPart;
        _constraintName = e._constraintName;
        _clause = e._clause;
    }

    /// <summary>The part of XML Schema (1 or 2) with the constraint that was broken, or -1.</summary>
    public int SchemaPart { get; private set; } = -1;

    /// <summary>The name of the constraint that was broken.</summary>
    public string? ConstraintName => _constraintName;

    /// <summary>The clause of the constraint that was broken.</summary>
    public string? ConstraintClauseNumber => _clause;

    /// <summary>The constraint and clause, <c>name.clause</c>.</summary>
    public string ConstraintReference => _constraintName + "." + _clause;

    /// <summary>A sentence pointing to the constraint in the XML Schema 1.1 specification, or null.</summary>
    public string? ConstraintReferenceMessage =>
        SchemaPart == -1
            ? null
            : "See http://www.w3.org/TR/xmlschema11-" + SchemaPart + "/#" + _constraintName + " clause " + _clause;

    /// <summary>The message.</summary>
    public string Message { get; set; }

    /// <summary>"ValidationException: " and the message, as in the Java.</summary>
    public override string ToString() => "ValidationException: " + Message;

    /// <summary>The public identifier of the document with the error, if known.</summary>
    public string? PublicId { get; set; }

    /// <summary>The URI of the document with the error, if known.</summary>
    public string? SystemId { get; set; }

    /// <summary>The line of the error, or -1.</summary>
    public int LineNumber { get; set; } = -1;

    /// <summary>The column of the error, or -1.</summary>
    public int ColumnNumber { get; set; } = -1;

    /// <summary>The failure itself, which is its location.</summary>
    public ILocation Locator => this;

    /// <summary>A copy of the failure's location.</summary>
    public ILocation SaveLocation() => new Loc(this);

    /// <summary>Copies a location's public and system identifiers, line and column (nothing if it's null).</summary>
    public void SetLocator(ILocation? locator)
    {
        if (locator is not null)
        {
            PublicId = locator.PublicId;
            SystemId = locator.SystemId;
            LineNumber = locator.LineNumber;
            ColumnNumber = locator.ColumnNumber;
        }
    }

    /// <summary>Sets the error code, a local name in the <c>err</c> namespace (null for none).</summary>
    public void SetErrorCode(string? errorCode) =>
        ErrorCodeQName = errorCode is null ? null : new StructuredQName("err", NamespaceUri.Err, errorCode);

    /// <summary>The error code: its local part if it's in the <c>err</c> namespace, its EQName otherwise, or null.</summary>
    public string? ErrorCode
    {
        get
        {
            if (ErrorCodeQName is null)
            {
                return null;
            }
            return ErrorCodeQName.HasUri(NamespaceUri.Err) ? ErrorCodeQName.LocalPart : ErrorCodeQName.EQName;
        }
    }

    /// <summary>The error code, or null.</summary>
    public StructuredQName? ErrorCodeQName { get; set; }

    /// <summary>The schema type the value was being validated against, if known.</summary>
    public ISchemaType? SchemaType { get; set; }

    /// <summary>An exception for this failure, made once and then kept.</summary>
    public ValidationException MakeException()
    {
        if (_exception is not null)
        {
            _exception.MaybeSetLocation(this);
            return _exception;
        }
        var ve = new ValidationException(this);
        if (ErrorCodeQName is null)
        {
            ve.SetErrorCode("FORG0001");
        }
        else
        {
            ve.ErrorCodeQName = ErrorCodeQName;
        }
        ve.HasBeenReported = _errorHasBeenReported;
        _exception = ve;
        return ve;
    }

    /// <summary>Throws the failure as an exception.</summary>
    /// <exception cref="ValidationException">Always.</exception>
    public AtomicValue AsAtomic() => throw MakeException();

    /// <summary>Whether the failure has been reported already.</summary>
    public bool HasBeenReported
    {
        get => _errorHasBeenReported;
        set
        {
            _errorHasBeenReported = value;
            if (_exception is not null)
            {
                _exception.HasBeenReported = value;
            }
        }
    }

    /// <summary>A description of where the failure happened, for messages ("" until paths are ported).</summary>
    [SuppressMessage("Performance", "CA1822:Mark members as static", Justification = "It will describe this failure's location once paths are ported.")]
    public string ValidationLocationText => new StringBuilder(256).ToString();
}
