// Ported from net/sf/saxon/functions/CollatingFunctionFree.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Expr.Parser;
using Sagain.Om;
using Sagain.Trans;

namespace Sagain.Functions;

/// <summary>
/// A function that takes a collation as an argument (its last). A call becomes a call on the
/// <see cref="CollatingFunctionFixed"/> version, without the argument, when the collation is
/// known statically; otherwise the collation is bound when the function is called.
/// </summary>
internal class CollatingFunctionFree : SystemFunction
{
    /// <summary>The position (from 0) of the collation argument.</summary>
    protected virtual int CollationArgument => Arity - 1;

    /// <inheritdoc/>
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
        var c = arguments[CollationArgument];
        if (c is StringLiteral sl)
        {
            var coll = sl.Stringify();
            try
            {
                var collUri = new JavaUri(coll);
                if (!collUri.IsAbsolute)
                {
                    // Java resolves with ResolveURI.makeAbsolute()
                    var baseUri = StaticBaseUriString ?? throw new FormatException("no base URI");
                    coll = new JavaUri(baseUri).Resolve(collUri).ToString();
                }
            }
            catch (FormatException)
            {
                visitor.StaticContext.IssueWarning(
                    "Cannot resolve relative collation URI " + coll, "SXWN9034", c.Location);
            }
            var newArgs = new Expression[arguments.Length - 1];
            Array.Copy(arguments, 0, newArgs, 0, newArgs.Length);
            return BindCollation(coll).MakeFunctionCall(newArgs);
        }
        else if (Literal.IsEmptySequence(c))
        {
            var coll = visitor.StaticContext.DefaultCollationName;
            var newArgs = new Expression[arguments.Length - 1];
            Array.Copy(arguments, 0, newArgs, 0, newArgs.Length);
            return BindCollation(coll).MakeFunctionCall(newArgs);
        }
        return null;
    }

    /// <summary>The version of the function that uses a given collation.</summary>
    /// <param name="collationName">The collation's URI.</param>
    /// <exception cref="XPathException">The collation isn't known.</exception>
    public CollatingFunctionFixed BindCollation(string collationName)
    {
        var config = RetainedStaticContext.Configuration;
        var version = RetainedStaticContext.PackageData.HostLanguageVersion;
        var fixedFn = (CollatingFunctionFixed)config.MakeSystemFunction(FunctionName.LocalPart, Arity - 1, version)!;
        fixedFn.RetainedStaticContext = RetainedStaticContext;
        fixedFn.SetCollationName(collationName);
        return fixedFn;
    }

    /// <summary>Makes a collation URI absolute.</summary>
    /// <param name="collationName">The collation URI as written.</param>
    /// <param name="expressionBaseUri">The static base URI, or null if unknown.</param>
    /// <exception cref="XPathException">The URI is relative with no base URI, or invalid (FOCH0002).</exception>
    public static string ExpandCollationUri(string collationName, string? expressionBaseUri)
    {
        if (collationName is null)
        {
            throw new ArgumentNullException(nameof(collationName));
        }
        try
        {
            var collationUri = new JavaUri(collationName);
            if (!collationUri.IsAbsolute)
            {
                if (expressionBaseUri is null)
                {
                    throw new XPathException("Cannot resolve relative collation URI '" + collationName +
                                             "': unknown or invalid base URI", "FOCH0002");
                }
                collationName = new JavaUri(expressionBaseUri).Resolve(collationUri).ToString();
            }
        }
        catch (FormatException)
        {
            throw new XPathException("Collation name '" + collationName + "' is not a valid URI", "FOCH0002");
        }
        return collationName;
    }

    /// <inheritdoc/>
    public override ISequence Call(IXPathContext context, ISequence[] arguments)
    {
        if (arguments is null)
        {
            throw new ArgumentNullException(nameof(arguments));
        }
        var c = CollationArgument;
        var collArg = arguments[c].Head();
        var collation = collArg is null ? RetainedStaticContext.DefaultCollationName : collArg.StringValue;
        collation = ExpandCollationUri(collation, RetainedStaticContext.StaticBaseUriString);
        var fixedFn = BindCollation(collation);
        var retainedArgs = new ISequence[arguments.Length - 1];
        Array.Copy(arguments, 0, retainedArgs, 0, c);
        if (c + 1 < Arity)
        {
            // The Java copies Arity - c items, one too many; but the collation is always the last
            // argument in Saxon-HE, so this is never reached (SAXON-BUGS.md, 28).
            Array.Copy(arguments, c + 1, retainedArgs, c, Arity - c - 1);
        }
        return fixedFn.Call(context, retainedArgs);
    }
}
