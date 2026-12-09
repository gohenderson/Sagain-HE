// Ported from net/sf/saxon/expr/instruct/GlobalParam.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Om;
using Saxon.Trans;

namespace Saxon.Expr.Instruct;

/// <summary>
/// A global parameter: in XQuery, an external variable. Its value is the one supplied, converted
/// to its type, or else its default.
/// </summary>
/// <remarks>Not ported: tracing tags and <c>export</c>'s flags (SEF files).</remarks>
public sealed class GlobalParam : GlobalVariable
{
    /// <summary>Whether a value must be supplied because the type has no default (XSLT).</summary>
    public bool IsImplicitlyRequiredParam { get; set; }

    /// <inheritdoc/>
    public override ISequence EvaluateVariable(IXPathContext context, Component? target)
    {
        var controller = (context ?? throw new ArgumentNullException(nameof(context))).Controller!;
        var b = controller.GetBindery(PackageData!);
        var failure = b.GetFailure(this);
        if (failure is not null)
        {
            throw failure;
        }
        var val = b.GetGlobalVariableValue(this);
        if (val is not null)
        {
            return val;
        }
        val = controller.GetConvertedParameter(VariableQName, RequiredType, context);
        if (val is not null)
        {
            return b.SaveGlobalVariableValue(this, val);
        }
        if (IsRequiredParam)
        {
            throw new XPathException("No value supplied for required parameter $" + VariableQName.DisplayName)
                .WithXPathContext(context)
                .WithLocation(this)
                .WithErrorCode(PackageData!.IsXslt ? "XTDE0050" : "XPDY0002");
        }
        if (IsImplicitlyRequiredParam)
        {
            throw new XPathException("A value must be supplied for parameter $" + VariableQName.DisplayName +
                                     " because there is no default value for the required type")
                .WithXPathContext(context)
                .WithLocation(this)
                .WithErrorCode("XTDE0700");
        }
        // evaluate and keep the default value
        return ActuallyEvaluate(context, target);
    }
}
