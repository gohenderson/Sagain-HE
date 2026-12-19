// Ported from net/sf/saxon/functions/CopyOfFn.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.


using Sagain.Expr;
using Sagain.Expr.Instruct;
using Sagain.Lib;
using Sagain.Om;
using Sagain.Trans;
using Sagain.Tree.Wrapper;
using Sagain.Value;

namespace Sagain.Functions;

/// <summary>
/// The function <c>copy-of()</c>. A static call compiles to a <see cref="CopyOf"/> instruction;
/// a dynamic call makes virtual copies.
/// </summary>
internal class CopyOfFn : SystemFunction
{
    /// <inheritdoc/>
    public override int GetCardinality(Expression[] args) =>
        (args ?? throw new ArgumentNullException(nameof(args)))[0].Cardinality;

    /// <inheritdoc/>
    public override ISequence Call(IXPathContext context, ISequence[] arguments)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }
        // SAXON-BUGS.md 132: copy-of#0 isn't registered as a context item accessor, so a dynamic
        // call with no context item reaches here; the Java fails with a NullPointerException.
        ISequence @in = arguments.Length == 0
            ? (ISequence?)context.ContextItem
              ?? throw new XPathException("Context item for " + FunctionName.DisplayName + " is absent", "XPDY0002")
            : arguments[0];
        var input = @in.Iterate();
        var output = ItemMappingIterator.Map(input, item =>
        {
            if (item is not INodeInfo node)
            {
                return item;
            }
            var vc = VirtualCopy.MakeVirtualCopy(node);
            if (RetainedStaticContext.PackageData.IsXslt)
            {
                vc.TreeInfo.IsCopyAccumulators = true;
            }
            return vc;
        });
        return new LazySequence(output);
    }

    /// <inheritdoc/>
    public override Expression MakeFunctionCall(params Expression[] arguments)
    {
        var arg = arguments is null || arguments.Length == 0 ? new ContextItemExpression() : arguments[0];
        var fn = new CopyOf(arg, true, Validation.Preserve, null, false);
        fn.IsCopyAccumulators = true;
        fn.SetSchemaAware(false);
        return fn;
    }
}
