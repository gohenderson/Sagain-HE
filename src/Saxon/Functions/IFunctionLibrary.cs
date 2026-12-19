// Ported from net/sf/saxon/functions/FunctionLibrary.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Om;
using Sagain.Trans;

namespace Sagain.Functions;

/// <summary>A library of functions, which binds a function call's name and arity to a function.</summary>
/// <remarks>
/// Not ported: <c>setConfiguration</c>. <see cref="IsAvailable"/> takes no schema: Saxon-HE imports none.
/// </remarks>
internal interface IFunctionLibrary
{
    /// <summary>Whether the library has a function with this name and arity.</summary>
    /// <param name="symbolicName">The name and arity.</param>
    /// <param name="languageLevel">The XPath version times ten (31 for 3.1).</param>
    bool IsAvailable(SymbolicName.F symbolicName, int languageLevel);

    /// <summary>
    /// Binds a function call: returns the expression for a call on the library's function with
    /// this name and arity, or null if the library has none.
    /// </summary>
    /// <param name="symbolicName">The name and arity.</param>
    /// <param name="staticArgs">The arguments.</param>
    /// <param name="keywords">For keyword arguments (XPath 4.0), the position of each in <paramref name="staticArgs"/>; or null.</param>
    /// <param name="env">The static context.</param>
    /// <param name="reasons">Where to add why a function wasn't found, for the error message.</param>
    /// <exception cref="XPathException">The function exists, but the call on it is wrong.</exception>
    Expression? Bind(SymbolicName.F symbolicName, Expression[] staticArgs, IDictionary<StructuredQName, int>? keywords,
                     IStaticContext env, IList<string> reasons);

    /// <summary>A copy of the library (or the library itself, if it can't change).</summary>
    IFunctionLibrary Copy();

    /// <summary>A function as a function item (for a named function reference or <c>function-lookup()</c>).</summary>
    /// <param name="functionName">The function's name and arity.</param>
    /// <param name="staticContext">The static context.</param>
    /// <returns>The function, or null if the library hasn't got it.</returns>
    /// <exception cref="XPathException">The function can't be made.</exception>
    IFunctionItem? GetFunctionItem(SymbolicName.F functionName, IStaticContext staticContext);
}
