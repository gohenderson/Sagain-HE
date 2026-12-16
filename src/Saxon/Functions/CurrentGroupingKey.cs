// Ported from net/sf/saxon/functions/CurrentGroupingKey.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.


using Sagain.Expr;
using Sagain.Om;
using Sagain.Trans;
using Sagain.Value;

namespace Sagain.Functions;

/// <summary>
/// The XSLT function <c>current-grouping-key()</c>. A static call becomes a
/// <see cref="CurrentGroupingKeyCall"/>; a dynamic call fails before XSLT 4.0.
/// </summary>
internal class CurrentGroupingKey : ContextAccessorFunction
{
    /// <inheritdoc/>
    public override Expression MakeFunctionCall(params Expression[] arguments) => new CurrentGroupingKeyCall();

    /// <inheritdoc/>
    public override IFunctionItem BindContext(IXPathContext context)
    {
        if (RetainedStaticContext.PackageData.HostLanguageVersion < 40)
        {
            throw new XPathException("Dynamic call on current-grouping-key() fails (the current group is absent)", "XTDE1071");
        }
        var gi = (context ?? throw new ArgumentNullException(nameof(context))).CurrentGroupIterator
                 ?? throw new XPathException("There is no current grouping key", "XTDE1071");
        return new ConstantFunction(FunctionName, gi.CurrentGroupingKey!, SequenceType.AtomicSequence);
    }

    /// <inheritdoc/>
    public override ISequence Call(IXPathContext context, ISequence[] arguments) =>
        throw new XPathException("Dynamic call on current-grouping-key() fails (the current group is absent)", "XTDE1071");
}
