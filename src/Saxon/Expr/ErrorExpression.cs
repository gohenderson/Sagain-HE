// Ported from net/sf/saxon/expr/ErrorExpression.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr.Elab;
using Sagain.Expr.Parser;
using Sagain.Om;
using Sagain.Trace;
using Sagain.Trans;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Expr;

/// <summary>
/// An expression that throws an error when evaluated: it stands in for an expression that
/// failed at compile time with an error that must only be raised if it's actually evaluated.
/// </summary>
/// <remarks>
/// The Java keeps an <c>XmlProcessingError</c>; this keeps the <see cref="XPathException"/>
/// itself.
/// </remarks>
internal class ErrorExpression : Expression
{
    private Expression? _original;

    /// <summary>An error with code XXXX9999 and message "Unspecified error".</summary>
    public ErrorExpression()
        : this("Unspecified error", "XXXX9999", false)
    {
    }

    /// <summary>An error with a message and code.</summary>
    /// <param name="message">The message.</param>
    /// <param name="errorCode">The error code's local part (in the standard error namespace).</param>
    /// <param name="isTypeError">Whether it's a type error.</param>
    public ErrorExpression(string message, string errorCode, bool isTypeError)
        : this(new XPathException(message, errorCode).AsTypeErrorIf(isTypeError))
    {
    }

    /// <summary>An expression that throws a given error.</summary>
    /// <param name="exception">The error.</param>
    public ErrorExpression(XPathException exception)
    {
        Exception = exception ?? throw new ArgumentNullException(nameof(exception));
    }

    /// <summary>
    /// An expression that throws an error found while compiling, such as an XSLT instruction
    /// that is reported only if it is evaluated.
    /// </summary>
    /// <param name="error">The error.</param>
    public ErrorExpression(Sagain.Api.IXmlProcessingError error)
        : this(FromProcessingError(error))
    {
    }

    private static XPathException FromProcessingError(Sagain.Api.IXmlProcessingError error)
    {
        if (error is null)
        {
            throw new ArgumentNullException(nameof(error));
        }
        if (error is XmlProcessingException xpe)
        {
            return xpe.XPathException;
        }
        var err = new XPathException(error.Message).WithLocation(error.Location).AsTypeErrorIf(error.IsTypeError);
        if (error.ErrorCode is not null)
        {
            err.ErrorCodeQName = error.ErrorCode;
        }
        return err;
    }

    /// <summary>The error to throw.</summary>
    public XPathException Exception { get; }

    /// <summary>Whether the error is a type error.</summary>
    public bool IsTypeError => Exception.IsTypeError;

    /// <summary>The error message.</summary>
    public string Message => Exception.Message;

    /// <summary>The error code's local part, or null if it has none.</summary>
    public string? ErrorCodeLocalPart => Exception.ErrorCodeQName?.LocalPart;

    /// <inheritdoc/>
    public override bool ImplementsStaticTypeCheck => true;

    /// <summary>Returns this: an error expression is compatible with any type.</summary>
    /// <param name="req">The required type.</param>
    /// <param name="backwardsCompatible">Whether XPath 1.0 compatibility mode is on.</param>
    /// <param name="roleSupplier">Describes the expression's role.</param>
    /// <param name="visitor">The expression visitor.</param>
    public override Expression StaticTypeCheck(SequenceType req, bool backwardsCompatible,
                                               Func<RoleDiagnostic> roleSupplier, ExpressionVisitor visitor) => this;

    /// <summary>Sets the expression that this one replaced, for display.</summary>
    /// <param name="expression">The original expression.</param>
    public void SetOriginalExpression(Expression? expression) => _original = expression;

    /// <inheritdoc/>
    public override Expression TypeCheck(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo) => this;

    /// <inheritdoc/>
    public override Expression Optimize(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo) => this;

    /// <inheritdoc/>
    public override int GetImplementationMethod() => EvaluateMethod | IterateMethod;

    private XPathException MakeError(IXPathContext? context)
    {
        var err = new XPathException(Exception.Message)
            .WithLocation(Exception.Location)
            .MaybeWithLocation(Location)
            .MaybeWithContext(context)
            .AsTypeErrorIf(Exception.IsTypeError);
        if (Exception.ErrorCodeQName is not null)
        {
            err.ErrorCodeQName = Exception.ErrorCodeQName;
        }
        return err;
    }

    /// <summary>Throws the error.</summary>
    /// <param name="context">The dynamic context.</param>
    /// <exception cref="XPathException">Always.</exception>
    public override IItem? EvaluateItem(IXPathContext context) => throw MakeError(context);

    /// <summary>Throws the error.</summary>
    /// <param name="context">The dynamic context.</param>
    /// <exception cref="XPathException">Always.</exception>
    public override ISequenceIterator Iterate(IXPathContext context) => throw MakeError(context);

    /// <inheritdoc/>
    public override IItemType ItemType => ErrorType.Instance;

    /// <inheritdoc/>
    protected override int ComputeCardinality() => StaticProperty.AllowsZeroOrMore;

    /// <inheritdoc/>
    public override Expression Copy(RebindingMap rebindings)
    {
        var e2 = new ErrorExpression(Exception);
        e2.SetOriginalExpression(_original);
        ExpressionTool.CopyLocationInfo(this, e2);
        return e2;
    }

    /// <inheritdoc/>
    public override string ExpressionName => "errorExpr";

    /// <inheritdoc/>
    public override string ToString() => _original is not null ? _original.ToString() : "error(\"" + Message + "\")";

    /// <inheritdoc/>
    public override string ToShortString() =>
        _original is not null ? _original.ToShortString() : "error(\"" + Message + "\")";

    /// <inheritdoc/>
    public override Elaborator GetElaborator() => new ErrorExpressionElaborator();

    private sealed class ErrorExpressionElaborator : PullElaborator
    {
        public override PullEvaluator ElaborateForPull()
        {
            var expr = (ErrorExpression)Expression;
            return context => throw expr.MakeError(context);
        }
    }

    /// <inheritdoc/>
    /// <remarks>The <c>isTypeErr</c> attribute is "1" for a type error, as SEF loading reads it; the
    /// Java writes it the wrong way round (SAXON-BUGS.md, bug 144).</remarks>
    public override void Export(ExpressionPresenter output)
    {
        output.StartElement("error", this);
        output.EmitAttribute("message", Exception.Message);
        if (Exception.ErrorCodeQName is not null)
        {
            output.EmitAttribute("code", Exception.ErrorCodeQName.LocalPart);
        }
        output.EmitAttribute("isTypeErr", Exception.IsTypeError ? "1" : "0");
        output.EndElement();
    }
}
