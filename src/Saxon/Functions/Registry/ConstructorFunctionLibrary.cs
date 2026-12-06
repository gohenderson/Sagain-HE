// Ported from net/sf/saxon/functions/registry/ConstructorFunctionLibrary.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Expr;
using Saxon.Om;
using Saxon.Trans;
using Saxon.Type;

namespace Saxon.Functions.Registry;

/// <summary>
/// The constructor functions for the built-in atomic types, such as <c>xs:date('2026-01-01')</c>:
/// a call binds to a cast that allows an empty sequence.
/// </summary>
/// <remarks>
/// Not ported: constructor functions for list and union types (<c>xs:NMTOKENS</c>,
/// <c>xs:numeric</c>, …), which come with casting to them; XPath 4.0's zero-argument form;
/// constructor functions as function items (<c>getFunctionItem</c>); and constructor functions
/// for schema types, since Saxon-HE imports no schema.
/// </remarks>
public sealed class ConstructorFunctionLibrary : IFunctionLibrary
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
        if (type is IAtomicType { IsAbstract: true })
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
        if (type == AnySimpleType.Instance)
        {
            reasons.Add("Abstract type used in constructor function: {" + uri + '}' + localName);
            return null;
        }
        throw new NotSupportedException("Constructor functions for list and union types aren't ported yet");
    }

    /// <inheritdoc/>
    public IFunctionLibrary Copy() => this;
}
