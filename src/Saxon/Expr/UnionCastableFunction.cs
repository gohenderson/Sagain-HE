// Ported from net/sf/saxon/expr/UnionCastableFunction.java (Saxon-HE 13.1).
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
/// Whether a value can be cast to a union type: the function behind <c>castable as</c> with a
/// union type, such as <c>$x castable as xs:numeric</c>.
/// </summary>
internal class UnionCastableFunction : UnionConstructorFunction
{
    /// <summary>Creates the function.</summary>
    /// <param name="targetType">The union type.</param>
    /// <param name="resolver">Resolves namespace prefixes in strings; or null.</param>
    /// <param name="allowEmpty">Whether an empty sequence is castable.</param>
    public UnionCastableFunction(IUnionType targetType, INamespaceResolver? resolver, bool allowEmpty)
        : base(targetType, resolver, allowEmpty)
    {
    }

    /// <summary><c>function(item()*) as xs:boolean</c>: the function atomizes its argument itself.</summary>
    public override IFunctionItemType FunctionItemType =>
        new SpecificFunctionType([SequenceType.AnySequence], SequenceType.SingleBoolean);

    /// <summary>Null: the function has no name.</summary>
    public override StructuredQName? FunctionName => null;

    // Atomizes the sequence itself, to tell atomization failures from casting failures.
    private bool EffectiveBooleanValue(ISequenceIterator iter, IXPathContext context)
    {
        var count = 0;
        for (var item = iter.Next(); item is not null; item = iter.Next())
        {
            if (item is INodeInfo)
            {
                var atomizedValue = item.Atomize();
                var length = SequenceTool.GetLength(atomizedValue);
                count += length;
                if (count > 1)
                {
                    return false;
                }
                if (length != 0)
                {
                    var av = atomizedValue.Head()!;
                    if (!Castable(av, context))
                    {
                        return false;
                    }
                }
            }
            else if (item is AtomicValue av)
            {
                count++;
                if (count > 1)
                {
                    return false;
                }
                if (!Castable(av, context))
                {
                    return false;
                }
            }
            else
            {
                throw new XPathException("Input to 'castable' operator cannot be atomized", "XPTY0004");
            }
        }
        return count != 0 || IsAllowEmpty;
    }

    private bool Castable(AtomicValue value, IXPathContext context)
    {
        try
        {
            Cast(value, context);
            return true;
        }
        catch (XPathException)
        {
            return false;
        }
    }

    /// <summary>Whether the argument can be cast to the union type.</summary>
    /// <param name="context">The dynamic context.</param>
    /// <param name="arguments">The argument: any sequence.</param>
    /// <exception cref="XPathException">An item can't be atomized (XPTY0004).</exception>
    public override ISequence Call(IXPathContext context, ISequence[] arguments)
    {
        if (arguments is null)
        {
            throw new ArgumentNullException(nameof(arguments));
        }
        return BooleanValue.Get(EffectiveBooleanValue(arguments[0].Iterate(), context));
    }
}
