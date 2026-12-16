// Ported from net/sf/saxon/expr/ListConstructorFunction.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Functions;
using Sagain.Om;
using Sagain.Trace;
using Sagain.Trans;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Expr;

/// <summary>
/// Casting to a list type, such as <c>xs:NMTOKENS</c>: the function behind <c>cast as</c> and
/// the constructor function for a list type.
/// </summary>
internal class ListConstructorFunction : AbstractFunction
{
    /// <summary>Creates the function.</summary>
    /// <param name="targetType">The list type.</param>
    /// <param name="resolver">Resolves namespace prefixes in strings; or null.</param>
    /// <param name="allowEmpty">Whether an empty sequence is allowed (and gives an empty sequence).</param>
    public ListConstructorFunction(IListType targetType, INamespaceResolver? resolver, bool allowEmpty)
    {
        TargetType = targetType ?? throw new ArgumentNullException(nameof(targetType));
        NamespaceResolver = resolver;
        IsAllowEmpty = allowEmpty;
        MemberType = targetType.ItemType;
    }

    /// <summary>The list type.</summary>
    public IListType TargetType { get; }

    /// <summary>The type of the list's items.</summary>
    public ISimpleType MemberType { get; }

    /// <summary>Resolves namespace prefixes in strings; or null.</summary>
    public INamespaceResolver? NamespaceResolver { get; }

    /// <summary>Whether an empty sequence is allowed.</summary>
    public bool IsAllowEmpty { get; }

    /// <inheritdoc/>
    public override IFunctionItemType FunctionItemType
    {
        get
        {
            IAtomicType resultType = BuiltInAtomicType.AnyAtomic;
            if (MemberType.IsAtomicType)
            {
                resultType = (IAtomicType)MemberType;
            }
            var argType = IsAllowEmpty ? SequenceType.OptionalAtomic : SequenceType.SingleAtomic;
            return new SpecificFunctionType([argType], SequenceType.MakeZeroOrMore(resultType));
        }
    }

    /// <summary>The name of the list type.</summary>
    public override StructuredQName? FunctionName => TargetType.StructuredQName;

    /// <inheritdoc/>
    public override string Description => FunctionName!.DisplayName;

    /// <inheritdoc/>
    public override int Arity => 1;

    /// <summary>Casts the argument to the list type.</summary>
    /// <param name="context">The dynamic context.</param>
    /// <param name="arguments">The argument: an atomic value, or empty.</param>
    /// <exception cref="XPathException">
    /// The argument is empty but mustn't be, or isn't a string (XPTY0004); or isn't a valid list.
    /// </exception>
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
        if (arguments[0].Head() is not AtomicValue val)
        {
            if (IsAllowEmpty)
            {
                return AtomicArray.EmptyAtomicArray;
            }
            throw new XPathException("Cast expression does not allow an empty sequence to be supplied", "XPTY0004")
            {
                IsTypeError = true,
            };
        }
        if (val is not StringValue || val is AnyUriValue)
        {
            throw new XPathException("Only xs:string and xs:untypedAtomic can be cast to a list type", "XPTY0004")
            {
                IsTypeError = true,
            };
        }
        var rules = context.Configuration.ConversionRules;
        var cs = val.UnicodeStringValue;
        var failure = TargetType.ValidateContent(cs, NamespaceResolver, rules);
        if (failure is not null)
        {
            throw failure.MakeException();
        }
        return TargetType.GetTypedValue(cs, NamespaceResolver, rules);
    }

    /// <inheritdoc/>
    public override void Export(ExpressionPresenter output)
    {
        output.StartElement("acFnRef");
        output.EmitAttribute("name", TargetType.StructuredQName!.EQName);
        output.EmitAttribute("flags", IsAllowEmpty ? "le" : "l");
        output.EndElement();
    }
}
