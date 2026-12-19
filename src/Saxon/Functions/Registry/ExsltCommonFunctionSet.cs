// Ported from net/sf/saxon/functions/registry/ExsltCommonFunctionSet.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Om;
using Sagain.Type;
using Sagain.Type.GNode;
using Sagain.Value;

namespace Sagain.Functions.Registry;

/// <summary>
/// The EXSLT common function library (<c>http://exslt.org/common</c>):
/// <c>exsl:node-set()</c> and <c>exsl:object-type()</c>. Available in all Saxon editions.
/// </summary>
internal sealed class ExsltCommonFunctionSet : BuiltInFunctionSet
{
    /// <summary>The function set. (Java <c>getInstance()</c>.)</summary>
    public static ExsltCommonFunctionSet Instance { get; } = new();

    private ExsltCommonFunctionSet()
    {
        Register("node-set", 1, e => e.Populate(() => new NodeSetFn(), AnyItemType.Instance, Opt, 0)
                .Arg(0, AnyItemType.Instance, Opt, Empty));

        Register("object-type", 1, e => e.Populate(() => new ObjectTypeFn(), BuiltInAtomicType.String, One, 0)
                .Arg(0, AnyItemType.Instance, One, null));
    }

    /// <inheritdoc/>
    public override NamespaceUri Namespace => NamespaceUri.ExsltCommon;

    /// <inheritdoc/>
    public override string ConventionalPrefix => "exsltCommon";

    /// <summary><c>exsl:node-set()</c>: returns its argument unchanged.</summary>
    public class NodeSetFn : SystemFunction
    {
        /// <inheritdoc/>
        public override ISequence Call(IXPathContext context, ISequence[] arguments)
        {
            if (arguments is null)
            {
                throw new ArgumentNullException(nameof(arguments));
            }
            return arguments[0];
        }
    }

    /// <summary>
    /// <c>exsl:object-type()</c>: <c>"node-set"</c>, <c>"string"</c>, <c>"number"</c> or
    /// <c>"boolean"</c> for the XPath 1.0 types, otherwise the name of the item's type.
    /// </summary>
    public class ObjectTypeFn : SystemFunction
    {
        /// <inheritdoc/>
        public override ISequence Call(IXPathContext context, ISequence[] arguments)
        {
            if (context is null)
            {
                throw new ArgumentNullException(nameof(context));
            }
            if (arguments is null)
            {
                throw new ArgumentNullException(nameof(arguments));
            }
            var th = context.Configuration.TypeHierarchy;
            var value = arguments[0].Head();
            var type = SaxonType.GetItemType(value, th);
            if (th.IsSubType(type, AnyXNodeType.Instance))
            {
                return StringValue.Bmp("node-set");
            }
            if (th.IsSubType(type, BuiltInAtomicType.String))
            {
                return StringValue.Bmp("string");
            }
            if (NumericType.IsNumericType(type))
            {
                return StringValue.Bmp("number");
            }
            if (th.IsSubType(type, BuiltInAtomicType.Boolean))
            {
                return StringValue.Bmp("boolean");
            }
            return new StringValue(type.ToString() ?? string.Empty);
        }
    }
}
