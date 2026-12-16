// Ported from net/sf/saxon/expr/UnionConstructorFunction.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Functions;
using Sagain.Lib;
using Sagain.Om;
using Sagain.Trans;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Expr;

/// <summary>
/// Casting to a union type, such as <c>xs:numeric</c>: the function behind <c>cast as</c> and
/// the constructor function for a union type.
/// </summary>
/// <remarks>Not ported: the Java's unused <c>getOperandRole</c>.</remarks>
internal class UnionConstructorFunction : AbstractFunction
{
    /// <summary>Creates the function.</summary>
    /// <param name="targetType">The union type.</param>
    /// <param name="resolver">Resolves namespace prefixes in strings; or null.</param>
    /// <param name="allowEmpty">Whether an empty sequence is allowed (and gives an empty sequence).</param>
    public UnionConstructorFunction(IUnionType targetType, INamespaceResolver? resolver, bool allowEmpty)
    {
        TargetType = targetType ?? throw new ArgumentNullException(nameof(targetType));
        NamespaceResolver = resolver;
        IsAllowEmpty = allowEmpty;
    }

    /// <summary>Whether an empty sequence is allowed.</summary>
    public bool IsAllowEmpty { get; }

    /// <summary>The union type.</summary>
    public IUnionType TargetType { get; }

    /// <summary>Resolves namespace prefixes in strings; or null.</summary>
    public INamespaceResolver? NamespaceResolver { get; }

    /// <inheritdoc/>
    public override IFunctionItemType FunctionItemType
    {
        get
        {
            var resultType = TargetType.ResultTypeOfCast;
            var argType = IsAllowEmpty ? SequenceType.OptionalAtomic : SequenceType.SingleAtomic;
            return new SpecificFunctionType([argType], resultType);
        }
    }

    /// <summary>The name of the union type.</summary>
    public override StructuredQName? FunctionName => TargetType.TypeName;

    /// <inheritdoc/>
    public override string Description => FunctionName!.DisplayName;

    /// <inheritdoc/>
    public override int Arity => 1;

    /// <summary>Casts a value to the union type.</summary>
    /// <param name="value">The value.</param>
    /// <param name="context">The dynamic context.</param>
    /// <exception cref="XPathException">The value can't be cast (FORG0001).</exception>
    public IAtomicSequence Cast(AtomicValue value, IXPathContext context)
    {
        if (value is null)
        {
            throw new ArgumentNullException(nameof(value));
        }
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }
        var rules = context.Configuration.ConversionRules;
        // 1. If the value is a string or untypedAtomic, try casting to each of the member types
        if (value is StringValue and not AnyUriValue)
        {
            try
            {
                return TargetType.GetTypedValue(value.UnicodeStringValue, NamespaceResolver, rules);
            }
            catch (ValidationException e)
            {
                throw e.WithErrorCode("FORG0001");
            }
        }
        // 2. If the value is an instance of a type in the transitive membership of the union, return it unchanged
        var label = value.ItemType;
        var memberTypes = TargetType.PlainMemberTypes;
        if (TargetType.IsPlainType)
        {
            // 2a. Is the type annotation itself a member type of the union?
            foreach (var member in memberTypes)
            {
                if (label.Equals(member))
                {
                    return value;
                }
            }
            // 2b. Failing that, is some supertype of the type annotation a member type of the union?
            if (IsInstanceOfMember(label, memberTypes))
            {
                return value;
            }
        }
        // 3. If the value can be cast to any of the member types, return the result of that cast
        foreach (var type in memberTypes)
        {
            if (type is IAtomicType atomic)
            {
                var c = rules.GetConverter(value.ItemType, atomic);
                if (c?.Convert(value) is AtomicValue result)
                {
                    // 3b. If the union type has constraining facets then the value must satisfy these
                    if (!TargetType.IsPlainType)
                    {
                        if (TargetType.CheckAgainstFacets(result, rules) is null)
                        {
                            return result;
                        }
                    }
                    else
                    {
                        return result;
                    }
                }
            }
        }
        throw new XPathException("Cannot convert the supplied value to " + TargetType.Description, "FORG0001");
    }

    /// <summary>Casts the argument to the union type.</summary>
    /// <param name="context">The dynamic context.</param>
    /// <param name="arguments">The argument: an atomic value, or empty.</param>
    /// <exception cref="XPathException">The argument is empty but mustn't be (XPTY0004), or can't be cast (FORG0001).</exception>
    public override ISequence Call(IXPathContext context, ISequence[] arguments)
    {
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
        return Cast(val, context);
    }

    /// <summary>Casts a value to a union type.</summary>
    /// <param name="value">The value.</param>
    /// <param name="targetType">The union type.</param>
    /// <param name="nsResolver">Resolves namespace prefixes in strings; or null.</param>
    /// <param name="rules">The conversion rules.</param>
    /// <exception cref="XPathException">The value can't be cast (FORG0001).</exception>
    public static IAtomicSequence Cast(AtomicValue value, IUnionType targetType, INamespaceResolver? nsResolver, ConversionRules rules)
    {
        if (value is null)
        {
            throw new ArgumentNullException(nameof(value));
        }
        if (targetType is null)
        {
            throw new ArgumentNullException(nameof(targetType));
        }
        if (rules is null)
        {
            throw new ArgumentNullException(nameof(rules));
        }
        // 1. If the value is a string or untypedAtomic, try casting to each of the member types
        if (value is StringValue and not AnyUriValue)
        {
            try
            {
                return targetType.GetTypedValue(value.UnicodeStringValue, nsResolver, rules);
            }
            catch (ValidationException e)
            {
                e.SetErrorCode("FORG0001");
                throw;
            }
        }
        // 2. If the value is an instance of a type in the transitive membership of the union, return it unchanged
        var label = value.ItemType;
        var memberTypes = targetType.PlainMemberTypes;
        // 2a. Is the type annotation itself a member type of the union?
        foreach (var member in memberTypes)
        {
            if (label.Equals(member))
            {
                return value;
            }
        }
        // 2b. Failing that, is some supertype of the type annotation a member type of the union?
        if (IsInstanceOfMember(label, memberTypes))
        {
            return value;
        }
        // 3. If the value can be cast to any of the member types, return the result of that cast
        foreach (var type in memberTypes)
        {
            if (type is IAtomicType atomic && rules.GetConverter(value.ItemType, atomic)?.Convert(value) is AtomicValue result)
            {
                return result;
            }
        }
        throw new XPathException("Cannot convert the supplied value to " + targetType.Description, "FORG0001");
    }

    // Whether the label or one of its supertypes is one of the member types.
    private static bool IsInstanceOfMember(IAtomicType label, IReadOnlyList<IPlainType> memberTypes)
    {
        foreach (var member in memberTypes)
        {
            IAtomicType? t = label;
            while (t is not null)
            {
                if (t.Equals(member))
                {
                    return true;
                }
                t = t.BaseType as IAtomicType;
            }
        }
        return false;
    }
}
