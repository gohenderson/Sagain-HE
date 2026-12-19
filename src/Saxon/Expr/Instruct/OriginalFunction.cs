// Ported from net/sf/saxon/expr/instruct/OriginalFunction.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.



using Sagain.Functions;
using Sagain.Om;
using Sagain.Trace;
using Sagain.Type;

namespace Sagain.Expr.Instruct;

/// <summary>
/// The function <c>xsl:original</c> refers to in an overriding function: the overridden
/// function of the used package, called as its own component.
/// </summary>
internal class OriginalFunction : AbstractFunction, IContextOriginator
{
    private readonly UserFunction _userFunction;

    /// <summary>Makes the function.</summary>
    /// <param name="component">The overridden function's component.</param>
    public OriginalFunction(Component component)
    {
        Component = component ?? throw new ArgumentNullException(nameof(component));
        _userFunction = (UserFunction)component.Actor;
    }

    /// <summary>The overridden function's component.</summary>
    public Component Component { get; }

    /// <inheritdoc/>
    public override ISequence Call(IXPathContext context, ISequence[] arguments)
    {
        var c2 = (XPathContextMajor)_userFunction.MakeNewContext(context, this);
        c2.SetCurrentComponent(Component);
        return _userFunction.Call(c2, arguments);
    }

    /// <inheritdoc/>
    public override IFunctionItemType FunctionItemType => _userFunction.FunctionItemType;

    /// <inheritdoc/>
    public override StructuredQName? FunctionName => _userFunction.FunctionName;

    /// <inheritdoc/>
    public override int Arity => _userFunction.Arity;

    /// <inheritdoc/>
    public override string Description => _userFunction.Description;

    /// <summary>The name of the package the overridden function is in.</summary>
    public string? ContainingPackageName => Component.ContainingPackage?.PackageName;

    /// <inheritdoc/>
    public override void Export(ExpressionPresenter output)
    {
        var options = output.Options;
        output.StartElement("origF");
        output.EmitAttribute("name", FunctionName!);
        output.EmitAttribute("arity", Arity);
        output.EmitAttribute("pack", options.PackageMap is { } map && Component.ContainingPackage is { } pack &&
            map.TryGetValue(pack, out var id) ? id.ToString(System.Globalization.CultureInfo.InvariantCulture) : "null");
        output.EndElement();
    }
}
