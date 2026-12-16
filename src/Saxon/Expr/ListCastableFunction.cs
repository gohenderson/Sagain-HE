// Ported from net/sf/saxon/expr/ListCastableFunction.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Om;
using Sagain.Trans;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Expr;

/// <summary>
/// Whether a value can be cast to a list type: the function behind <c>castable as</c> with a
/// list type, such as <c>$x castable as xs:NMTOKENS</c>.
/// </summary>
/// <remarks>
/// The argument is atomized, as for a union type; the Java takes its items as atomic values, so
/// a node fails with a <c>ClassCastException</c> (SAXON-BUGS.md).
/// </remarks>
internal class ListCastableFunction : ListConstructorFunction
{
    /// <summary>Creates the function.</summary>
    /// <param name="targetType">The list type.</param>
    /// <param name="resolver">Resolves namespace prefixes in strings; or null.</param>
    /// <param name="allowEmpty">Whether an empty sequence is castable.</param>
    public ListCastableFunction(IListType targetType, INamespaceResolver? resolver, bool allowEmpty)
        : base(targetType, resolver, allowEmpty)
    {
    }

    /// <summary><c>function(item()*) as xs:boolean</c>.</summary>
    public override IFunctionItemType FunctionItemType =>
        new SpecificFunctionType([SequenceType.AnySequence], SequenceType.SingleBoolean);

    /// <summary>Null: the function has no name.</summary>
    public override StructuredQName? FunctionName => null;

    /// <summary>Whether the argument can be cast to the list type.</summary>
    /// <param name="context">The dynamic context.</param>
    /// <param name="arguments">The argument.</param>
    public override ISequence Call(IXPathContext context, ISequence[] arguments)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }
        if (arguments is null)
        {
            throw new ArgumentNullException(nameof(arguments));
        }
        // The Java casts the first item to an atomic value, so a node fails with a
        // ClassCastException (SAXON-BUGS.md); here the argument is atomized, as
        // UnionCastableFunction does.
        AtomicValue? val = null;
        var count = 0;
        var iter = arguments[0].Iterate();
        for (var item = iter.Next(); item is not null; item = iter.Next())
        {
            if (item is AtomicValue av)
            {
                val = av;
                count++;
            }
            else if (item is INodeInfo)
            {
                var atomized = item.Atomize();
                count += SequenceTool.GetLength(atomized);
                val ??= atomized.Head();
            }
            else
            {
                throw new XPathException("Input to 'castable' operator cannot be atomized", "XPTY0004");
            }
            if (count > 1)
            {
                return BooleanValue.False;
            }
        }
        if (val is null)
        {
            return BooleanValue.Get(IsAllowEmpty);
        }
        if (val is not StringValue || val is AnyUriValue)
        {
            return BooleanValue.False;
        }
        var rules = context.Configuration.ConversionRules;
        var failure = TargetType.ValidateContent(val.UnicodeStringValue, NamespaceResolver, rules);
        return BooleanValue.Get(failure is null);
    }
}
