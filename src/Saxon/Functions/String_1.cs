// Ported from net/sf/saxon/functions/String_1.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Expr.Elab;
using Sagain.Expr.Instruct;
using Sagain.Expr.Parser;
using Sagain.Om;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Functions;

/// <summary>The function <c>fn:string()</c> with one argument.</summary>
/// <remarks>
/// Streaming isn't ported, nor is the Java's shortcut for XSLT and XQuery's node
/// constructors (<c>SimpleNodeConstructor</c>).
/// </remarks>
internal class String_1 : ScalarSystemFunction
{
    /// <inheritdoc/>
    public override AtomicValue? Evaluate(IItem arg, IXPathContext context)
    {
        if (arg is null)
        {
            throw new ArgumentNullException(nameof(arg));
        }
        return new StringValue(arg.UnicodeStringValue);
    }

    /// <inheritdoc/>
    public override ISequence ResultWhenEmpty() => StringValue.EmptyString;

    /// <inheritdoc/>
    public override Expression? MakeOptimizedFunctionCall(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo, params Expression[] arguments)
    {
        if (visitor is null)
        {
            throw new ArgumentNullException(nameof(visitor));
        }
        if (arguments is null)
        {
            throw new ArgumentNullException(nameof(arguments));
        }
        var th = visitor.Configuration.TypeHierarchy;
        var arg = arguments[0];
        if (th.IsSubType(arg.ItemType, BuiltInAtomicType.String) && arg.Cardinality == StaticProperty.ExactlyOne)
        {
            return arg;
        }
        if (arg is SimpleNodeConstructor snc && arg.Cardinality == StaticProperty.ExactlyOne)
        {
            return snc.Select;
        }
        return null;
    }

    /// <inheritdoc/>
    public override Elaborator GetElaborator() => new StringFnElaborator();

    /// <summary>Evaluates <c>string(E)</c> as the string value of E.</summary>
    public class StringFnElaborator : StringElaborator
    {
        /// <inheritdoc/>
        public override UnicodeStringEvaluator ElaborateForUnicodeString(bool zeroLengthWhenAbsent)
        {
            var fnc = (SystemFunctionCall)Expression;
            return fnc.GetArg(0).MakeElaborator().ElaborateForUnicodeString(true);
        }

        /// <inheritdoc/>
        public override StringEvaluator ElaborateForString(bool zeroLengthWhenAbsent)
        {
            var fnc = (SystemFunctionCall)Expression;
            return fnc.GetArg(0).MakeElaborator().ElaborateForString(true);
        }
    }
}
