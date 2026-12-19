// Ported from net/sf/saxon/functions/Concat31.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Linq;
using System.Text;
using Sagain.Expr;
using Sagain.Expr.Elab;
using Sagain.Expr.Oper;
using Sagain.Expr.Parser;
using Sagain.Om;
using Sagain.Str;
using Sagain.Trans;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Functions;

/// <summary>The function <c>fn:concat()</c> of XPath 3.1, which takes two or more single values.</summary>
internal class Concat31 : SystemFunction, IPushableFunction
{
    /// <inheritdoc/>
    protected override ISequence? ResultIfEmpty(int arg) => null;

    /// <inheritdoc/>
    public override IFunctionItemType FunctionItemType =>
        new SpecificFunctionType(Enumerable.Repeat(SequenceType.OptionalAtomic, Arity).ToArray(), SequenceType.SingleString);

    /// <inheritdoc/>
    /// <remarks>Warns about concatenating booleans, which may have been meant as <c>or</c>.</remarks>
    public override Expression? MakeOptimizedFunctionCall(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo,
                                                          params Expression[] arguments)
    {
        if (visitor is null)
        {
            throw new ArgumentNullException(nameof(visitor));
        }
        if (arguments is null)
        {
            throw new ArgumentNullException(nameof(arguments));
        }
        if (arguments.Length >= 2 && OperandArray.Every(arguments,
                arg => arg.Cardinality == StaticProperty.ExactlyOne && ReferenceEquals(arg.ItemType, BuiltInAtomicType.Boolean)))
        {
            visitor.StaticContext.IssueWarning(
                "Did you intend to apply string concatenation to boolean operands? "
                + "Perhaps you intended 'or' rather than '||'. "
                + "To suppress this warning, use string() on the arguments.", "SXWN9035", arguments[0].Location);
        }
        return null;
    }

    /// <inheritdoc/>
    public override ISequence Call(IXPathContext context, ISequence[] arguments)
    {
        if (arguments is null)
        {
            throw new ArgumentNullException(nameof(arguments));
        }
        var builder = new UnicodeBuilder();
        foreach (var arg in arguments)
        {
            var val = arg.Materialize();
            if (val.Length > 1)
            {
                throw new XPathException("Prior to 4.0, arguments to concat() must be single items", "XPTY0004").AsTypeError();
            }
            var head = val.Head();
            if (head is not null)
            {
                builder.Append(head.UnicodeStringValue);
            }
        }
        return new StringValue(builder.ToUnicodeString());
    }

    /// <inheritdoc/>
    public void Process(Event.IOutputter destination, IXPathContext context, ISequence[] arguments)
    {
        if (destination is null)
        {
            throw new ArgumentNullException(nameof(destination));
        }
        if (arguments is null)
        {
            throw new ArgumentNullException(nameof(arguments));
        }
        var output = destination.GetStringReceiver(false, Loc.None);
        output.Open();
        foreach (var arg in arguments)
        {
            var head = arg.Head();
            if (head is not null)
            {
                output.Accept(head.UnicodeStringValue);
            }
        }
        output.Close();
    }

    /// <inheritdoc/>
    public override SequenceType GetRequiredType(int arg) => Details.ParamTypes[0]!;

    /// <inheritdoc/>
    public override Elaborator GetElaborator() => new Concat31FnElaborator();

    /// <summary>Evaluates <c>concat()</c>.</summary>
    public class Concat31FnElaborator : StringElaborator
    {
        /// <inheritdoc/>
        public override bool ReturnZeroLengthWhenAbsent => true;

        /// <inheritdoc/>
        public override UnicodeStringEvaluator ElaborateForUnicodeString(bool zeroLengthWhenAbsent)
        {
            var fnc = (SystemFunctionCall)Expression;
            var arity = fnc.Arity;
            switch (arity)
            {
                case 2:
                    {
                        var e0 = fnc.GetArg(0).MakeElaborator().ElaborateForUnicodeString(true);
                        var e1 = fnc.GetArg(1).MakeElaborator().ElaborateForUnicodeString(true);
                        return cxt => e0(cxt)!.Concat(e1(cxt)!);
                    }
                case 3:
                    {
                        var e0 = fnc.GetArg(0).MakeElaborator().ElaborateForUnicodeString(true);
                        var e1 = fnc.GetArg(1).MakeElaborator().ElaborateForUnicodeString(true);
                        var e2 = fnc.GetArg(2).MakeElaborator().ElaborateForUnicodeString(true);
                        return cxt => e0(cxt)!.Concat(e1(cxt)!).Concat(e2(cxt)!);
                    }
                default:
                    {
                        var evaluators = new UnicodeStringEvaluator[arity];
                        for (var i = 0; i < arity; i++)
                        {
                            evaluators[i] = fnc.GetArg(i).MakeElaborator().ElaborateForUnicodeString(true);
                        }
                        return cxt =>
                        {
                            var builder = new UnicodeBuilder();
                            for (var i = 0; i < arity; i++)
                            {
                                builder.Append(evaluators[i](cxt)!);
                            }
                            return builder.ToUnicodeString();
                        };
                    }
            }
        }

        /// <inheritdoc/>
        public override StringEvaluator ElaborateForString(bool zeroLengthWhenAbsent)
        {
            var fnc = (SystemFunctionCall)Expression;
            var arity = fnc.Arity;
            switch (arity)
            {
                case 2:
                    {
                        var e0 = fnc.GetArg(0).MakeElaborator().ElaborateForString(true);
                        var e1 = fnc.GetArg(1).MakeElaborator().ElaborateForString(true);
                        return cxt => e0(cxt) + e1(cxt);
                    }
                case 3:
                    {
                        var e0 = fnc.GetArg(0).MakeElaborator().ElaborateForString(true);
                        var e1 = fnc.GetArg(1).MakeElaborator().ElaborateForString(true);
                        var e2 = fnc.GetArg(2).MakeElaborator().ElaborateForString(true);
                        return cxt => e0(cxt) + e1(cxt) + e2(cxt);
                    }
                default:
                    {
                        var evaluators = new StringEvaluator[arity];
                        for (var i = 0; i < arity; i++)
                        {
                            evaluators[i] = fnc.GetArg(i).MakeElaborator().ElaborateForString(true);
                        }
                        return cxt =>
                        {
                            var builder = new StringBuilder();
                            for (var i = 0; i < arity; i++)
                            {
                                builder.Append(evaluators[i](cxt));
                            }
                            return builder.ToString();
                        };
                    }
            }
        }
    }
}
