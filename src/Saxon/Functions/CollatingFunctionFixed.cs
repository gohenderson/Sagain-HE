// Ported from net/sf/saxon/functions/CollatingFunctionFixed.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Expr.Parser;
using Sagain.Expr.Sort;
using Sagain.Lib;
using Sagain.Trace;
using Sagain.Trans;
using Sagain.Type;

namespace Sagain.Functions;

/// <summary>
/// A function that uses a collation, with the collation known statically: either the default
/// collation, or one given as a literal argument, which the function no longer takes.
/// </summary>
/// <remarks>
/// Only the Unicode code point collation is available so far, so any other collation name
/// gives FOCH0002, also when a loaded SEF file names one (<see cref="ImportAttributes"/>).
/// </remarks>
internal abstract class CollatingFunctionFixed : SystemFunction, IStatefulSystemFunction
{
    private string? _collationName;
    private IAtomicComparer? _atomicComparer;

    /// <summary>
    /// Whether the function matches substrings (as <c>contains()</c> does), so that the collation
    /// must be able to.
    /// </summary>
    public virtual bool IsSubstringMatchingFunction => false;

    /// <summary>The collation the function uses.</summary>
    public IStringCollator? StringCollator { get; private set; }

    /// <summary>The collation's URI.</summary>
    public string? CollationName => _collationName;

    /// <inheritdoc/>
    /// <remarks>Setting it binds the default collation if none has been bound.</remarks>
    public override RetainedStaticContext RetainedStaticContext
    {
        get => base.RetainedStaticContext;
        set
        {
            base.RetainedStaticContext = value;
            if (_collationName is null)
            {
                _collationName = value.DefaultCollationName;
                try
                {
                    AllocateCollator();
                }
                catch (XPathException)
                {
                    // the error is reported when the function is called (as in the Java)
                }
            }
        }
    }

    /// <summary>Sets the collation.</summary>
    /// <param name="collationName">The collation's URI.</param>
    /// <exception cref="XPathException">The collation isn't known (FOCH0002) or can't match substrings (FOCH0004).</exception>
    public void SetCollationName(string collationName)
    {
        _collationName = collationName;
        AllocateCollator();
    }

    private void AllocateCollator()
    {
        StringCollator = RetainedStaticContext.Configuration.GetCollation(_collationName);
        if (StringCollator is null)
        {
            throw new XPathException("Unknown collation " + _collationName, "FOCH0002");
        }
        if (IsSubstringMatchingFunction)
        {
            if (StringCollator is SimpleCollation simple)
            {
                StringCollator = simple.SubstringMatcher;
            }
            if (StringCollator is ISubstringMatcher)
            {
                return;
            }
            throw new XPathException("The collation requested for " + FunctionName.DisplayName +
                                     " does not support substring matching", "FOCH0004");
        }
    }

    /// <summary>Allocates the comparer at compile time, when the types of the values are known.</summary>
    /// <param name="type0">The type of the first values (Java's <c>ErrorType</c> if they can't occur).</param>
    /// <param name="type1">The type of the second values.</param>
    /// <param name="env">The static context.</param>
    protected void PreAllocateComparer(IItemType type0, IItemType type1, IStaticContext env)
    {
        if (type0 is null)
        {
            throw new ArgumentNullException(nameof(type0));
        }
        if (type1 is null)
        {
            throw new ArgumentNullException(nameof(type1));
        }
        if (env is null)
        {
            throw new ArgumentNullException(nameof(env));
        }
        if (type0 is ErrorType || type1 is ErrorType)
        {
            _atomicComparer = EqualityComparer.Instance;
            return;
        }
        var specVersion = env.XPathVersion;
        _atomicComparer = GenericAtomicComparer.MakeAtomicComparer(
            (BuiltInAtomicType)((IAtomicType)type0).BuiltInBaseType!, (BuiltInAtomicType)((IAtomicType)type1).BuiltInBaseType!,
            StringCollator, specVersion, env.MakeEarlyEvaluationContext());
    }

    /// <summary>The comparer allocated at compile time, if any.</summary>
    public IAtomicComparer? PreAllocatedAtomicComparer => _atomicComparer;

    /// <summary>The comparer to use at run time.</summary>
    /// <param name="context">The dynamic context.</param>
    public virtual IAtomicComparer GetAtomicComparer(IXPathContext context)
    {
        if (_atomicComparer is not null)
        {
            return _atomicComparer.ProvideContext(context);
        }
        var specVersion = RetainedStaticContext.PackageData.HostLanguageVersion;
        return new GenericAtomicComparer(StringCollator, specVersion, context);
    }

    /// <inheritdoc/>
    public SystemFunction Copy()
    {
        SystemFunction copy = MakeFunction(FunctionName.LocalPart, RetainedStaticContext, Arity);
        if (copy is CollatingFunctionFree free)
        {
            copy = free.BindCollation(_collationName!);
        }
        if (copy is CollatingFunctionFixed fixedCopy)
        {
            fixedCopy._collationName = _collationName;
            fixedCopy._atomicComparer = _atomicComparer;
            fixedCopy.StringCollator = StringCollator;
            return fixedCopy;
        }
        throw new InvalidOperationException();
    }

    /// <inheritdoc/>
    public override void ExportAttributes(ExpressionPresenter output)
    {
        if (_collationName != Lib.NamespaceConstant.CodepointCollationUri)
        {
            output.EmitAttribute("collation", _collationName);
        }
    }

    /// <inheritdoc/>
    public override void ImportAttributes(IReadOnlyDictionary<string, string> attributes)
    {
        if (attributes is not null && attributes.TryGetValue("collation", out var collationName))
        {
            SetCollationName(collationName);
        }
    }
}
