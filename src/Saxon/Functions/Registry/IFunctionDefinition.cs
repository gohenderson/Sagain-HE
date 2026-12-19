// Ported from net/sf/saxon/functions/registry/FunctionDefinition.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Om;

namespace Sagain.Functions.Registry;

/// <summary>
/// What a function call needs to know about a function's parameters to match the arguments
/// to them: their names, how many must be supplied, and their default values.
/// </summary>
internal interface IFunctionDefinition
{
    /// <summary>The function's name.</summary>
    StructuredQName FunctionName { get; }

    /// <summary>The number of parameters (the greatest arity).</summary>
    int NumberOfParameters { get; }

    /// <summary>The number of parameters that must be supplied (the least arity).</summary>
    int MinimumArity { get; }

    /// <summary>The name of a parameter.</summary>
    /// <param name="i">Its position (from 0).</param>
    StructuredQName GetParameterName(int i);

    /// <summary>Makes the expression giving a parameter's default value, or null if it has none.</summary>
    /// <param name="i">Its position (from 0).</param>
    Func<Expression?>? GetDefaultValueExpression(int i);

    /// <summary>The position of the parameter with a name, or -1 if there's none.</summary>
    /// <param name="name">The name.</param>
    int GetPositionOfParameter(StructuredQName name);
}
