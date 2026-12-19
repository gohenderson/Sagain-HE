// Ported from net/sf/saxon/functions/Error.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Globalization;
using Sagain.Expr;
using Sagain.Expr.Parser;
using Sagain.Om;
using Sagain.Pattern.NodeTest;
using Sagain.Trans;
using Sagain.Type;
using Sagain.Type.GNode;
using Sagain.Value;

namespace Sagain.Functions;

/// <summary>The function <c>fn:error()</c>, with zero to three arguments.</summary>
internal class Error : SystemFunction
{
    /// <inheritdoc/>
    public override int GetSpecialProperties(Expression[] arguments) =>
        base.GetSpecialProperties(arguments) & ~StaticProperty.NoNodesNewlyCreated;

    /// <summary>Whether a call is vacuous: it is, since it never returns.</summary>
    public static bool IsVacuousExpression => true;

    /// <summary>Raises the error (Java <c>error</c>, the name of the class here).</summary>
    /// <param name="context">The dynamic context.</param>
    /// <param name="errorCode">The error code, or null.</param>
    /// <param name="desc">The description, or null.</param>
    /// <param name="errObject">The error object, or null.</param>
    /// <returns>Never returns.</returns>
    /// <exception cref="UserDefinedXPathException">Always.</exception>
    public IItem? RaiseError(IXPathContext context, QNameValue? errorCode, StringValue? desc, ISequenceIterator? errObject)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }
        QNameValue? qname = null;
        if (Arity > 0)
        {
            qname = errorCode;
        }
        qname ??= new QNameValue("err", NamespaceUri.Err,
                                 Arity == 1 ? "FOTY0004" : "FOER0000",
                                 BuiltInAtomicType.QName, false);
        string description;
        if (Arity > 1)
        {
            description = desc is null ? "" : desc.StringValue;
        }
        else
        {
            description = "Error signalled by application call on error()";
        }
        var e = new UserDefinedXPathException(description);
        e.WithErrorCode(qname.StructuredQName).WithXPathContext(context);
        if (Arity > 2 && errObject is not null)
        {
            var errorObject = SequenceTool.ToGroundedValue(errObject);
            if (errorObject.Length == 1)
            {
                var root = errorObject.Head();
                if (root is INodeInfo node && node.NodeKind == SaxonType.Document)
                {
                    var test = NamedXNodeType.Make(SaxonType.Element, NamespaceUri.Null, "error", context.Configuration);
                    var iter = node.IterateChildAxis(test);
                    var errorElement = (INodeInfo?)iter.Next();
                    if (errorElement is not null)
                    {
                        var module = errorElement.GetAttributeValue(NamespaceUri.Null, "module");
                        var line = ParseIntOrMinusOne(errorElement.GetAttributeValue(NamespaceUri.Null, "line"));
                        var col = ParseIntOrMinusOne(errorElement.GetAttributeValue(NamespaceUri.Null, "column"));
                        e.SetLocation(new Loc(module, line, col));
                    }
                }
            }
            e.ErrorObject = errorObject;
        }
        throw e;
    }

    // Java's Integer.parseInt, giving -1 for null or a bad number.
    private static int ParseIntOrMinusOne(string? value) =>
        value is not null && int.TryParse(value, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var n) ? n : -1;

    /// <inheritdoc/>
    public override ISequence Call(IXPathContext context, ISequence[] arguments)
    {
        if (arguments is null)
        {
            throw new ArgumentNullException(nameof(arguments));
        }
        switch (arguments.Length)
        {
            case 0:
                return RaiseError(context, null, null, null)!;
            case 1:
                var arg0 = (QNameValue?)arguments[0].Head() ?? new QNameValue("err", NamespaceUri.Err, "FOER0000");
                return RaiseError(context, arg0, null, null)!;
            case 2:
                return RaiseError(context, (QNameValue?)arguments[0].Head(), (StringValue?)arguments[1].Head(), null)!;
            case 3:
                return RaiseError(context, (QNameValue?)arguments[0].Head(), (StringValue?)arguments[1].Head(), arguments[2].Iterate())!;
            default:
                return null!;
        }
    }

    /// <summary>An error raised by <c>fn:error()</c>.</summary>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1034:Nested types should not be visible", Justification = "Keeps the Java's structure: Error.UserDefinedXPathException.")]
    public class UserDefinedXPathException : XPathException
    {
        /// <summary>Creates the error.</summary>
        /// <param name="message">The description.</param>
        public UserDefinedXPathException(string message)
            : base(message)
        {
        }

        /// <summary>Creates the error.</summary>
        public UserDefinedXPathException()
        {
        }

        /// <summary>Creates the error.</summary>
        /// <param name="message">The description.</param>
        /// <param name="innerException">The cause.</param>
        public UserDefinedXPathException(string message, Exception innerException)
            : base(message, innerException)
        {
        }
    }
}
