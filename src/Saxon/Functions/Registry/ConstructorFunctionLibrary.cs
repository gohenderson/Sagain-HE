// Ported from net/sf/saxon/functions/registry/ConstructorFunctionLibrary.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Functions.Hof;
using Sagain.Lib;
using Sagain.Om;
using Sagain.Trans;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Functions.Registry;

/// <summary>
/// The constructor functions for the built-in atomic types, such as <c>xs:date('2026-01-01')</c>:
/// a call binds to a cast that allows an empty sequence.
/// </summary>
/// <remarks>
/// Not ported: XPath 4.0's zero-argument form; and constructor functions for schema types,
/// since Saxon-HE imports no schema.
/// </remarks>
internal sealed class ConstructorFunctionLibrary : IFunctionLibrary
{
    /// <summary>Creates the library.</summary>
    /// <param name="config">The configuration.</param>
    public ConstructorFunctionLibrary(Configuration config)
    {
        Config = config;
    }

    /// <summary>The configuration.</summary>
    public Configuration Config { get; }

    /// <inheritdoc/>
    public bool IsAvailable(SymbolicName.F symbolicName, int languageLevel)
    {
        if (symbolicName is null)
        {
            throw new ArgumentNullException(nameof(symbolicName));
        }
        if (symbolicName.Arity != 1)
        {
            return false;
        }
        var name = symbolicName.ComponentName;
        if (!name.NamespaceUri.Equals(NamespaceUri.Schema))
        {
            return false;
        }
        var type = SaxonType.GetBuiltInSimpleType(name.NamespaceUri, name.LocalPart);
        if (type is null || type.IsComplexType)
        {
            return false;
        }
        if (type.IsAtomicType && ((IAtomicType)type).IsAbstract)
        {
            return false;
        }
        return type != AnySimpleType.Instance;
    }

    /// <inheritdoc/>
    public Expression? Bind(SymbolicName.F symbolicName, Expression[] staticArgs, IDictionary<StructuredQName, int>? keywords,
                            IStaticContext env, IList<string> reasons)
    {
        if (symbolicName is null)
        {
            throw new ArgumentNullException(nameof(symbolicName));
        }
        if (staticArgs is null)
        {
            throw new ArgumentNullException(nameof(staticArgs));
        }
        if (reasons is null)
        {
            throw new ArgumentNullException(nameof(reasons));
        }
        var uri = symbolicName.ComponentName.NamespaceUri;
        var localName = symbolicName.ComponentName.LocalPart;
        if (!uri.Equals(NamespaceUri.Schema))
        {
            // The Java looks next for a constructor function for a type in an imported schema;
            // Saxon-HE has none.
            return null;
        }
        if (symbolicName.Arity != 1)
        {
            reasons.Add("A constructor function must have exactly one argument");
            return null;
        }
        if (keywords is { Count: > 0 })
        {
            if (keywords.Count != 1)
            {
                reasons.Add("The keyword for the sole argument of a constructor function is 'value'");
                return null;
            }
            foreach (var kw in keywords)
            {
                if (kw.Key.EQName == "Q{}value")
                {
                    if (kw.Value != 0)
                    {
                        reasons.Add("The 'value' keyword in a constructor function call must be the first and only argument");
                        return null;
                    }
                }
                else
                {
                    reasons.Add("The argument keyword '" + kw.Key.EQName + " is not allowed in a constructor function call");
                    return null;
                }
            }
        }
        var type = SaxonType.GetBuiltInSimpleType(uri, localName);
        if (type is null)
        {
            reasons.Add("Unknown constructor function: {" + uri + '}' + localName);
            return null;
        }
        if (type.IsAtomicType)
        {
            var atomic = (IAtomicType)type;
            if (atomic.IsAbstract)
            {
                reasons.Add("Abstract type used in constructor function: {" + uri + '}' + localName);
                return null;
            }
            return new CastExpression(staticArgs[0], atomic, true)
            {
                IsOperandIsStringLiteral = staticArgs[0] is StringLiteral,
            };
        }
        if (type.IsUnionType)
        {
            var ucf = new UnionConstructorFunction((IUnionType)type, env.NamespaceResolver, true);
            return new StaticFunctionCall(ucf, staticArgs);
        }
        if (type == AnySimpleType.Instance)
        {
            reasons.Add("Abstract type used in constructor function: {" + uri + '}' + localName);
            return null;
        }
        var lcf = new ListConstructorFunction((IListType)type, env.NamespaceResolver, true);
        return new StaticFunctionCall(lcf, staticArgs);
    }

    /// <inheritdoc/>
    public IFunctionItem? GetFunctionItem(SymbolicName.F functionName, IStaticContext staticContext)
    {
        if (functionName is null)
        {
            throw new ArgumentNullException(nameof(functionName));
        }
        if (staticContext is null)
        {
            throw new ArgumentNullException(nameof(staticContext));
        }
        var arity = functionName.Arity;
        if (arity > 1)
        {
            return null;
        }
        if (arity == 0 && staticContext.PackageData.HostLanguageVersion < 40)
        {
            return null;
        }
        var uri = functionName.ComponentName.NamespaceUri;
        if (uri.Equals(NamespaceUri.Anonymous))
        {
            return null;
        }
        // Saxon-HE imports no schema, so only the built-in types have constructors.
        var type = uri.Equals(NamespaceUri.Schema) ? SaxonType.GetBuiltInSimpleType(uri, functionName.ComponentName.LocalPart) : null;
        if (type is null)
        {
            return null;
        }
        if (arity == 0)
        {
            // XPath 4.0 (Saxon-PE).
            return null;
        }
        var resolver = type.IsNamespaceSensitive ? staticContext.NamespaceResolver : null;
        return MakeConstructorFunction(type, staticContext.Configuration.ConversionRules, resolver);
    }

    /// <summary>A constructor function for a simple type, or null for an abstract type or a namespace-sensitive one without a resolver.</summary>
    /// <param name="type">The type.</param>
    /// <param name="rules">The conversion rules, for a union type.</param>
    /// <param name="resolver">The namespace resolver, for a namespace-sensitive type; or null.</param>
    public static IFunctionItem? MakeConstructorFunction(ISimpleType type, ConversionRules rules, INamespaceResolver? resolver)
    {
        if (type is null)
        {
            throw new ArgumentNullException(nameof(type));
        }
        if (ReferenceEquals(type, AnySimpleType.Instance) || ReferenceEquals(type, BuiltInAtomicType.AnyAtomic) ||
            ReferenceEquals(type, BuiltInAtomicType.Notation))
        {
            return null;
        }
        if (resolver is null && type.IsNamespaceSensitive)
        {
            return null;
        }
        if (type is IAtomicType atomic)
        {
            return new AtomicConstructorFunction(atomic, resolver);
        }
        if (type is IListType list)
        {
            return new ListConstructorFunction(list, resolver, true);
        }
        var union = (IUnionType)type;
        return new SimpleUnaryFunction(
            arg => arg.Head() is AtomicValue value
                ? UnionConstructorFunction.Cast(value, union, resolver, rules)
                : EmptySequence.Instance,
            SequenceType.OptionalAtomic,
            union.ResultTypeOfCast);
    }

    /// <inheritdoc/>
    public IFunctionLibrary Copy() => this;
}
