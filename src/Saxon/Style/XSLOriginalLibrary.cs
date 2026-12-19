// Ported from net/sf/saxon/style/XSLOriginalLibrary.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.



using Sagain.Expr;
using Sagain.Expr.Instruct;
using Sagain.Functions;
using Sagain.Om;
using Sagain.Trans;

namespace Sagain.Style;

/// <summary>
/// The function library that binds <c>xsl:original</c>, within an overriding function in
/// <c>xsl:override</c>, to the overridden function of the used package.
/// </summary>
internal sealed class XSLOriginalLibrary : IFunctionLibrary
{
    private XSLOriginalLibrary()
    {
    }

    /// <summary>The library.</summary>
    public static XSLOriginalLibrary Instance { get; } = new();

    /// <inheritdoc/>
    public Expression? Bind(SymbolicName.F symbolicName, Expression[] staticArgs, IDictionary<StructuredQName, int>? keywords,
                            IStaticContext env, IList<string> reasons)
    {
        if (reasons is null)
        {
            throw new ArgumentNullException(nameof(reasons));
        }
        try
        {
            return GetFunctionItem(symbolicName, env) is AbstractFunction target ? new StaticFunctionCall(target, staticArgs) : null;
        }
        catch (XPathException e)
        {
            reasons.Add(e.Message);
            return null;
        }
    }

    /// <inheritdoc/>
    public bool IsAvailable(SymbolicName.F symbolicName, int languageLevel) => false;

    /// <inheritdoc/>
    public IFunctionLibrary Copy() => this;

    /// <inheritdoc/>
    public IFunctionItem? GetFunctionItem(SymbolicName.F functionName, IStaticContext staticContext)
    {
        if (functionName is null)
        {
            throw new ArgumentNullException(nameof(functionName));
        }
        var containingElement = ExpressionContext.GetXsltElement(staticContext);
        if (functionName.ComponentKind != StandardNames.XslFunction ||
            !functionName.ComponentName.HasUri(NamespaceUri.Xslt) ||
            functionName.ComponentName.LocalPart != "original" ||
            containingElement is null)
        {
            return null;
        }
        var overridingFunction = (XSLFunction?)containingElement.FindAncestorElement(StandardNames.XslFunction)
            ?? throw new XPathException("Function name xsl:original can only be used within xsl:function", "XTSE3058");
        var originalName = overridingFunction.SymbolicName!;
        if (overridingFunction.Parent is not XSLOverride xslOverride)
        {
            throw new XPathException("Function name xsl:original can only be used within xsl:override", "XPST0017");
        }
        var use = (XSLUsePackage)xslOverride.Parent!;
        var overridden = use.UsedPackage!.GetComponent(originalName)
            ?? throw new XPathException("Function " + originalName + " does not exist in used package", "XTSE3058");
        return new OriginalFunction(overridden);
    }
}
