// Ported from net/sf/saxon/functions/hof/UnresolvedXQueryFunctionItem.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Om;
using Sagain.Query;
using Sagain.Trans;
using Sagain.Type;

namespace Sagain.Functions.Hof;

/// <summary>
/// A named function reference (<c>local:f#1</c>) to an XQuery function not compiled yet: the
/// reference it holds is bound to the function once it's compiled.
/// </summary>
internal class UnresolvedXQueryFunctionItem : AbstractFunction
{
    private readonly XQueryFunction _fd;
    private readonly SymbolicName.F _functionName;

    /// <summary>A reference to a function not compiled yet.</summary>
    /// <param name="fd">The function's declaration.</param>
    /// <param name="functionName">The name and arity.</param>
    /// <param name="reference">The reference, which is bound later.</param>
    public UnresolvedXQueryFunctionItem(XQueryFunction fd, SymbolicName.F functionName, UserFunctionReference reference)
    {
        _fd = fd ?? throw new ArgumentNullException(nameof(fd));
        _functionName = functionName ?? throw new ArgumentNullException(nameof(functionName));
        FunctionReference = reference ?? throw new ArgumentNullException(nameof(reference));
    }

    /// <inheritdoc/>
    public override IFunctionItemType FunctionItemType => new SpecificFunctionType(_fd.ArgumentTypes, _fd.ResultType);

    /// <inheritdoc/>
    public override StructuredQName FunctionName => _functionName.ComponentName;

    /// <inheritdoc/>
    public override int Arity => _functionName.Arity;

    /// <inheritdoc/>
    public override ISequence Call(IXPathContext context, ISequence[] arguments) =>
        ((IFunctionItem)FunctionReference.EvaluateItem(context)!).Call(context, arguments);

    /// <inheritdoc/>
    public override string Description => _functionName.ToString();

    /// <summary>The reference, bound once the function is compiled.</summary>
    public UserFunctionReference FunctionReference { get; }
}
