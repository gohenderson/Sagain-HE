// Ported from net/sf/saxon/expr/instruct/AttributeSet.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.


using Sagain.Event;
using Sagain.Om;
using Sagain.Trace;
using Sagain.Trans;

namespace Sagain.Expr.Instruct;

/// <summary>
/// The compiled form of the like-named <c>xsl:attribute-set</c> declarations of a package: a
/// component whose body is a sequence of attribute instructions.
/// </summary>
internal class AttributeSet : Actor
{
    private StructuredQName? _attributeSetName;

    /// <inheritdoc/>
    public override SymbolicName SymbolicName => new(StandardNames.XslAttributeSet, _attributeSetName!);

    /// <summary>Sets the name of the attribute set.</summary>
    /// <param name="attributeSetName">The name.</param>
    public void SetName(StructuredQName attributeSetName) => _attributeSetName = attributeSetName;

    /// <summary>Whether the attribute set is declared streamable.</summary>
    public bool IsDeclaredStreamable { get; set; }

    /// <summary>Sets the stack frame map, unless it is null.</summary>
    /// <param name="stackFrameMap">The stack frame map, or null.</param>
    public void SetStackFrameMap(SlotManager? stackFrameMap)
    {
        if (stackFrameMap is not null)
        {
            StackFrameMap = stackFrameMap;
        }
    }

    /// <summary>The dependencies of the body on the focus.</summary>
    public int FocusDependencies => Body!.Dependencies & StaticProperty.DependsOnFocus;

    /// <summary>Evaluates the attribute set, writing its attributes to the output.</summary>
    /// <param name="output">The destination.</param>
    /// <param name="context">The dynamic context, with the attribute set's stack frame.</param>
    /// <exception cref="XPathException">XTDE0640, if the attribute set invokes itself.</exception>
    public void Expand(IOutputter output, IXPathContext context)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }
        var controller = (XsltController)context.Controller!;
        var stack = controller.GetAttributeSetEvaluationStack();
        if (stack.Contains(this))
        {
            throw new XPathException("Attribute set " + ObjectName.EQName + " invokes itself recursively", "XTDE0640");
        }
        stack.Push(this);
        Expression.DispatchTailCall(Process(output, context));
        stack.Pop();
        if (stack.Count == 0)
        {
            controller.ReleaseAttributeSetEvaluationStack();
        }
    }

    /// <summary>The name of the attribute set.</summary>
    public StructuredQName ObjectName => _attributeSetName!;

    /// <inheritdoc/>
    public override void Export(ExpressionPresenter output)
    {
        output.StartElement("attributeSet");
        output.EmitAttribute("name", ObjectName);
        output.EmitAttribute("line", LineNumber);
        output.EmitAttribute("module", SystemId);
        output.EmitAttribute("slots", StackFrameMap!.NumberOfVariables);
        output.EmitAttribute("binds", DeclaringComponent!.ComponentBindings.Count);
        Body!.Export(output);
        output.EndElement();
    }
}
