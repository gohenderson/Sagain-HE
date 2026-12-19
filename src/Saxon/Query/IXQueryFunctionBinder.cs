// Ported from net/sf/saxon/query/XQueryFunctionBinder.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Functions;
using Sagain.Om;

namespace Sagain.Query;

/// <summary>A function library that holds the declarations of XQuery functions.</summary>
internal interface IXQueryFunctionBinder : IFunctionLibrary
{
    /// <summary>The declaration of the function with a name that accepts a number of arguments, or null.</summary>
    /// <param name="functionName">The name.</param>
    /// <param name="staticArgs">The number of arguments.</param>
    XQueryFunction? GetDeclaration(StructuredQName functionName, int staticArgs);
}
