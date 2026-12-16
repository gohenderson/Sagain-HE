// Ported from net/sf/saxon/functions/RegexGroup.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.



using Sagain.Expr;
using Sagain.Functions.Hof;
using Sagain.Ma.Map;
using Sagain.Om;
using Sagain.Trans;
using Sagain.Value;

namespace Sagain.Functions;

/// <summary>
/// The XSLT function <c>regex-group()</c>: a captured group of the current match of the
/// innermost <c>xsl:analyze-string</c>, or a zero-length string where there is none.
/// </summary>
internal class RegexGroup : ContextAccessorFunction
{
    /// <inheritdoc/>
    /// <remarks>
    /// Before XSLT 4.0 a dynamic call always returns a zero-length string; from 4.0 it returns
    /// the groups of the current match, captured when the function item was made.
    /// </remarks>
    public override IFunctionItem BindContext(IXPathContext context)
    {
        IFunctionItem alwaysEmptyFunction = new SimpleUnaryFunction(_ => StringValue.EmptyString,
                                                                    SequenceType.SingleInteger,
                                                                    SequenceType.SingleString);
        if (RetainedStaticContext.PackageData.HostLanguageVersion < 40)
        {
            return alwaysEmptyFunction;
        }
        var ri = (context ?? throw new ArgumentNullException(nameof(context))).CurrentRegexIterator
                 ?? throw new XPathException("There is no current group", "XTDE1061");
        var groups = ri.NumberOfGroups;
        var builder = AbstractFixedMap.GetBuilder(40);
        for (var i = 0; i <= groups; i++)
        {
            builder.Put(Int64Value.MakeIntegerValue(i), StringValue.MakeUStringValue(ri.GetRegexGroup(i)));
        }
        var map = builder.GetCompletedMap();
        var mapGetName = new StructuredQName("map", NamespaceUri.MapFunctions, "get");
        var lib = MapFunctionSet.GetInstance(40);
        var symbolicName = new SymbolicName.F(mapGetName, 3);
        var mapGet3 = lib.GetFunctionItem(symbolicName, RetainedStaticContext.Reinstate())!;
        int[] argMap = [1];
        return new CurriedFunction(mapGet3, [map, null, StringValue.EmptyString], argMap);
    }

    /// <inheritdoc/>
    public override ISequence Call(IXPathContext context, ISequence[] arguments)
    {
        var iter = (context ?? throw new ArgumentNullException(nameof(context))).CurrentRegexIterator;
        if (iter is null)
        {
            return StringValue.EmptyString;
        }
        var gp0 = (NumericValue)(arguments ?? throw new ArgumentNullException(nameof(arguments)))[0].Head()!;
        var s = iter.GetRegexGroup((int)gp0.ToLong());
        return StringValue.MakeUStringValue(s);
    }
}
