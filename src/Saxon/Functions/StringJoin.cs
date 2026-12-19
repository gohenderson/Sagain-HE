// Ported from net/sf/saxon/functions/StringJoin.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Expr.Parser;
using Sagain.Om;
using Sagain.Str;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Functions;

/// <summary>The function <c>fn:string-join()</c>, and Saxon's internal variant that gives () for ().</summary>
/// <remarks>
/// Not ported: <c>equals()</c>/<c>hashCode()</c>, which only function items use.
/// </remarks>
internal class StringJoin : FoldingFunction, IPushableFunction
{
    /// <summary>Whether an empty sequence gives an empty sequence (rather than a zero-length string).</summary>
    public bool ReturnEmptyIfEmpty { get; set; }

    /// <inheritdoc/>
    public override int GetCardinality(Expression[] args) =>
        ReturnEmptyIfEmpty ? StaticProperty.AllowsZeroOrOne : StaticProperty.ExactlyOne;

    /// <inheritdoc/>
    public override Expression? MakeOptimizedFunctionCall(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo,
                                                          params Expression[] arguments)
    {
        if (arguments is null)
        {
            throw new ArgumentNullException(nameof(arguments));
        }
        var e2 = base.MakeOptimizedFunctionCall(visitor, contextInfo, arguments);
        if (e2 is not null)
        {
            return e2;
        }
        var card = arguments[0].Cardinality;
        if (!Cardinality.AllowsMany(card))
        {
            if (Cardinality.AllowsZero(card) || !ReferenceEquals(arguments[0].ItemType.PrimitiveItemType, BuiltInAtomicType.String))
            {
                if (ReturnEmptyIfEmpty)
                {
                    return new CastExpression(arguments[0], BuiltInAtomicType.String, true);
                }
                return MakeCall("string", RetainedStaticContext, arguments[0]);
            }
            return arguments[0];
        }
        return null;
    }

    /// <inheritdoc/>
    public override IFold GetFold(IXPathContext context, params ISequence[] additionalArguments)
    {
        if (additionalArguments is null)
        {
            throw new ArgumentNullException(nameof(additionalArguments));
        }
        UnicodeString separator = EmptyUnicodeString.Instance;
        if (additionalArguments.Length > 0)
        {
            var sep = additionalArguments[0].Head();
            separator = sep is null ? EmptyUnicodeString.Instance : sep.UnicodeStringValue;
        }
        return new StringJoinFold(separator, ReturnEmptyIfEmpty);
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
        var separator = arguments.Length > 1 ? arguments[1].Head()!.UnicodeStringValue : EmptyUnicodeString.Instance;
        var output = destination.GetStringReceiver(false, Loc.None);
        output.Open();
        var first = true;
        var iter = arguments[0].Iterate();
        for (IItem? it; (it = iter.Next()) is not null;)
        {
            if (first)
            {
                first = false;
            }
            else
            {
                output.Accept(separator);
            }
            output.Accept(it.UnicodeStringValue);
        }
        output.Close();
    }

    private sealed class StringJoinFold : IFold
    {
        private int _position;
        private readonly UnicodeString _separator;
        private readonly UnicodeBuilder _data = new();
        private readonly bool _returnEmptyIfEmpty;

        public StringJoinFold(UnicodeString separator, bool returnEmptyIfEmpty)
        {
            _separator = separator;
            _returnEmptyIfEmpty = returnEmptyIfEmpty;
        }

        public void ProcessItem(IItem item)
        {
            if (_position == 0)
            {
                _data.Append(item.UnicodeStringValue);
                _position = 1;
            }
            else
            {
                _data.Append(_separator).Append(item.UnicodeStringValue);
            }
        }

        public bool IsFinished => false;

        public ISequence Result() =>
            _position == 0 && _returnEmptyIfEmpty ? EmptySequence.Instance : new StringValue(_data.ToUnicodeString());
    }
}
