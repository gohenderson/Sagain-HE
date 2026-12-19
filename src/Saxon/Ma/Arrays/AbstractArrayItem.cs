// Ported from net/sf/saxon/ma/arrays/AbstractArrayItem.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Text;
using Sagain.Expr;
using Sagain.Om;
using Sagain.Str;
using Sagain.Trace;
using Sagain.Trans;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Ma.Arrays;

/// <summary>The common implementation of the kinds of array.</summary>
/// <remarks>
/// Not ported: <c>deepEquals</c> (see <see cref="IFunctionItem"/>), and <c>getAnnotations</c> (XQuery).
/// </remarks>
internal abstract class AbstractArrayItem : ArrayItem
{
    private SequenceType? _memberType; // computed on demand

    /// <inheritdoc/>
    public override OperandRole[] GetOperandRoles() => [OperandRole.SingleAtomic];

    /// <summary>The atomized values of all the members, in order.</summary>
    public override IAtomicSequence Atomize()
    {
        // Atomizing recurses once for each level of nested arrays
        StackGuard.Check(StackGuard.ValueTooDeep);
        var list = new List<AtomicValue>(ArrayLength);
        foreach (var seq in Members())
        {
            SequenceTool.Supply(seq.Iterate(), item =>
            {
                foreach (var atom in item.Atomize())
                {
                    list.Add(atom);
                }
            });
        }
        return new AtomicArray(list);
    }

    /// <inheritdoc/>
    public override IFunctionItemType FunctionItemType => ArrayItemType.AnyArrayType;

    /// <inheritdoc/>
    public override StructuredQName? FunctionName => null;

    /// <inheritdoc/>
    public override string Description => "array";

    /// <inheritdoc/>
    public override int Arity => 1;

    /// <inheritdoc/>
    public override IXPathContext MakeNewContext(IXPathContext callingContext, IContextOriginator? originator) => callingContext;

    /// <summary>Calls the array as a function: gets the member at a position (counted from 1).</summary>
    /// <param name="context">The dynamic context.</param>
    /// <param name="arguments">The position, an integer.</param>
    public override ISequence Call(IXPathContext context, ISequence[] arguments)
    {
        if (arguments is null)
        {
            throw new ArgumentNullException(nameof(arguments));
        }
        var subscript = (IntegerValue)arguments[0].Head()!;
        return Get(ArrayFunctionSet.CheckSubscript(subscript, ArrayLength) - 1);
    }

    /// <summary>An array has no effective boolean value: FORG0006.</summary>
    public override bool EffectiveBooleanValue() =>
        throw new XPathException("Effective boolean value is not defined for arrays", "FORG0006");

    /// <summary>An array has no string value: FOTY0014.</summary>
    public override UnicodeString UnicodeStringValue =>
        throw new XPathException("An array has no string value", "FOTY0014");

    /// <inheritdoc/>
    public override bool IsTrustedResultType => false;

    /// <summary>Whether the other item is an array of the same length whose members are deep-equal to these, in order.</summary>
    /// <param name="other">The other function item.</param>
    /// <param name="context">The dynamic context.</param>
    /// <param name="options">The settings of the comparison.</param>
    public override bool DeepEqual40(IFunctionItem other, IXPathContext context, Functions.DeepEqual.DeepEqualOptions options)
    {
        if (other is ArrayItem that)
        {
            if (ArrayLength != that.ArrayLength)
            {
                return false;
            }
            for (var i = 0; i < ArrayLength; i++)
            {
                if (!Functions.DeepEqual.DeepEqualSequences(Get(i).Iterate(), that.Get(i).Iterate(), context, options))
                {
                    return false;
                }
            }
            return true;
        }
        return false;
    }

    /// <inheritdoc/>
    public override string ToString()
    {
        var buffer = new StringBuilder(256);
        buffer.Append('[');
        foreach (var seq in Members())
        {
            if (buffer.Length > 1)
            {
                buffer.Append(", ");
            }
            buffer.Append(seq);
        }
        buffer.Append(']');
        return buffer.ToString();
    }

    /// <inheritdoc/>
    public override SequenceType GetMemberType(TypeHierarchy th)
    {
        if (_memberType is null)
        {
            if (IsEmpty)
            {
                _memberType = SequenceType.MakeSequenceType(ErrorType.Instance, StaticProperty.ExactlyOne);
            }
            else
            {
                IItemType? contentType = null;
                var contentCard = StaticProperty.ExactlyOne;
                foreach (var s in Members())
                {
                    if (contentType is null)
                    {
                        contentType = SaxonType.GetItemType(s, th);
                        contentCard = SequenceTool.GetCardinality(s);
                    }
                    else
                    {
                        contentType = SaxonType.GetCommonSuperType(contentType, SaxonType.GetItemType(s, th));
                        contentCard = Cardinality.Union(contentCard, SequenceTool.GetCardinality(s));
                    }
                }
                _memberType = SequenceType.MakeSequenceType(contentType!, contentCard);
            }
        }
        return _memberType;
    }

    /// <inheritdoc/>
    public override void Export(ExpressionPresenter output)
    {
        output.StartElement("array");
        output.EmitAttribute("size", ArrayLength);
        foreach (var mem in Members())
        {
            Literal.ExportValue(mem, output);
        }
        output.EndElement();
    }
}
