// Ported from net/sf/saxon/functions/AvailableSystemProperties.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Expr.Parser;
using Sagain.Om;
using Sagain.Value;

namespace Sagain.Functions;

/// <summary>XSLT's <c>available-system-properties()</c>.</summary>
/// <remarks>The Java adds the Java system properties when external functions are allowed; .NET has none.</remarks>
internal class AvailableSystemProperties : SystemFunction
{
    private static readonly string[] Names =
    [
        "version", "vendor", "vendor-url", "product-name", "product-version", "is-schema-aware",
        "supports-serialization", "supports-backwards-compatibility", "supports-namespace-axis",
        "supports-streaming", "supports-dynamic-evaluation", "supports-higher-order-functions",
        "xpath-version", "xsd-version",
    ];

    /// <inheritdoc/>
    public override ISequence Call(IXPathContext context, ISequence[] arguments)
    {
        var myList = new List<AtomicValue>(Names.Length);
        foreach (var name in Names)
        {
            myList.Add(new QNameValue("xsl", NamespaceUri.Xslt, name));
        }
        return new AtomicArray(myList);
    }

    /// <inheritdoc/>
    public override Expression MakeFunctionCall(params Expression[] arguments) => new NotPreEvaluated(this, arguments);

    // A call that isn't evaluated at compile time.
    private sealed class NotPreEvaluated(SystemFunction target, Expression[] arguments) : SystemFunctionCall(target, arguments)
    {
        public override Expression PreEvaluate(ExpressionVisitor visitor) => this;
    }
}
