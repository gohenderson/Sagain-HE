// Ported from net/sf/saxon/style/PublicStylesheetFunctionLibrary.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.



using Sagain.Expr;
using Sagain.Functions;
using Sagain.Om;
using Sagain.Trans;

namespace Sagain.Style;

/// <summary>
/// A function library that gives access to the public and final functions of another library
/// of stylesheet functions: <c>xsl:evaluate</c> can call only those.
/// </summary>
internal class PublicStylesheetFunctionLibrary : IFunctionLibrary
{
    private readonly IFunctionLibrary _base;

    /// <summary>Makes the library.</summary>
    /// <param name="baseLibrary">The library whose public functions are made available.</param>
    public PublicStylesheetFunctionLibrary(IFunctionLibrary baseLibrary) => _base = baseLibrary;

    /// <inheritdoc/>
    public Expression? Bind(SymbolicName.F symbolicName, Expression[] staticArgs, IDictionary<StructuredQName, int>? keywords,
                            IStaticContext env, IList<string> reasons)
    {
        if (reasons is null)
        {
            throw new ArgumentNullException(nameof(reasons));
        }
        var baseCall = _base.Bind(symbolicName, staticArgs, null, env, reasons);
        if (baseCall is UserFunctionCall ufc)
        {
            var target = ufc.Function?.DeclaringComponent;
            var v = target?.Visibility;
            if (v is Visibility.Public or Visibility.Final)
            {
                return baseCall;
            }
            reasons.Add("The function exists, but does not have public visibility");
        }
        return null;
    }

    /// <inheritdoc/>
    public IFunctionItem? GetFunctionItem(SymbolicName.F functionName, IStaticContext staticContext)
    {
        var baseFunction = _base.GetFunctionItem(functionName, staticContext);
        if (baseFunction is Expr.Instruct.UserFunction uf)
        {
            var v = uf.DeclaredVisibility;
            if (v is Visibility.Public or Visibility.Final)
            {
                return baseFunction;
            }
        }
        return null;
    }

    /// <inheritdoc/>
    public bool IsAvailable(SymbolicName.F symbolicName, int languageLevel)
    {
        if (_base is StylesheetFunctionLibrary sfl)
        {
            var fn = sfl.StylesheetPackage.GetFunction(symbolicName);
            if (fn is not null)
            {
                var v = fn.DeclaredVisibility;
                return v is Visibility.Public or Visibility.Final;
            }
            return false;
        }
        return _base.IsAvailable(symbolicName, languageLevel);
    }

    /// <inheritdoc/>
    public IFunctionLibrary Copy() => this;
}
