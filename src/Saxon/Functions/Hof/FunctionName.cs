// Ported from net/sf/saxon/functions/hof/FunctionName.java (Saxon-HE 13.1).
// Copyright (c) 2012-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Expr;
using Saxon.Om;
using Saxon.Type;
using Saxon.Value;

namespace Saxon.Functions.Hof;

/// <summary>The function <c>function-name()</c>, a standard function in XPath 3.0.</summary>
public class FunctionName : SystemFunction
{
    /// <inheritdoc/>
    public override ISequence Call(IXPathContext context, ISequence[] arguments)
    {
        if (arguments is null)
        {
            throw new ArgumentNullException(nameof(arguments));
        }
        var f = (IFunctionItem)arguments[0].Head()!;
        var name = f.FunctionName;
        if (name is null || name.HasUri(NamespaceUri.Anonymous))
        {
            // (An anonymous name is used for inline functions.)
            return EmptySequence.Instance;
        }
        return new QNameValue(name, BuiltInAtomicType.QName);
    }
}
