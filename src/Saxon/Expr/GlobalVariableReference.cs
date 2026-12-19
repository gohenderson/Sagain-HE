// Ported from net/sf/saxon/expr/GlobalVariableReference.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr.Elab;
using Sagain.Expr.Instruct;
using Sagain.Expr.Parser;
using Sagain.Om;
using Sagain.Trace;
using Sagain.Trans;

namespace Sagain.Expr;

/// <summary>A reference to a global variable.</summary>
/// <remarks>
/// In XSLT, a reference has a binding slot in its component's bindings, by which it finds the
/// variable's component at run time (which may be an overriding variable in a package that
/// uses this one).
/// </remarks>
internal class GlobalVariableReference : VariableReference, IComponentInvocation
{
    private int _bindingSlot = -1;

    /// <summary>A reference to a variable not bound yet.</summary>
    /// <param name="name">The variable's name.</param>
    public GlobalVariableReference(StructuredQName name)
        : base(name)
    {
    }

    /// <summary>A reference to a global variable.</summary>
    /// <param name="var">The variable.</param>
    public GlobalVariableReference(GlobalVariable var)
        : base(var)
    {
    }

    /// <inheritdoc/>
    /// <exception cref="NotSupportedException">The binding isn't known.</exception>
    public override Expression Copy(RebindingMap rebindings)
    {
        if (Binding is null)
        {
            throw new NotSupportedException("Cannot copy a variable reference whose binding is unknown");
        }
        var reference = new GlobalVariableReference(VariableName);
        reference.CopyFrom(this);
        return reference;
    }

    /// <summary>The symbolic name of the variable.</summary>
    public SymbolicName SymbolicName => new(StandardNames.XslVariable, VariableName);

    /// <inheritdoc/>
    /// <exception cref="InvalidOperationException">The slot is already set.</exception>
    public int BindingSlot
    {
        get => _bindingSlot;
        set
        {
            if (_bindingSlot != -1)
            {
                throw new InvalidOperationException("Duplicate binding slot assignment");
            }
            _bindingSlot = value;
        }
    }

    /// <summary>The variable's component: setting it binds the reference to the component's variable.</summary>
    public Component Target
    {
        get => ((GlobalVariable)Binding!).DeclaringComponent!;
        set => Binding = (GlobalVariable)(value ?? throw new ArgumentNullException(nameof(value))).Actor;
    }

    /// <inheritdoc/>
    public Component? FixedTarget
    {
        get
        {
            var c = Target;
            var v = c.Visibility;
            return v is Visibility.Private or Visibility.Final ? c : null;
        }
    }

    /// <inheritdoc/>
    public override ISequence EvaluateVariable(IXPathContext c)
    {
        if (c is null)
        {
            throw new ArgumentNullException(nameof(c));
        }
        if (_bindingSlot >= 0)
        {
            if (c.CurrentComponent is null)
            {
                throw new InvalidOperationException("No current component");
            }
            var target = c.GetTargetComponent(_bindingSlot)!;
            if (target.IsHiddenAbstractComponent)
            {
                throw new XPathException("Cannot evaluate an abstract variable (" + VariableName.DisplayName +
                                         ") with no overriding declaration", "XTDE3052")
                    .WithLocation(Location);
            }
            var p = (GlobalVariable)target.Actor;
            return p.EvaluateVariable(c, target);
        }
        var b = (GlobalVariable)Binding!;
        return b.EvaluateVariable(c, b.DeclaringComponent);
    }

    /// <inheritdoc/>
    public override string ExpressionName => "gVarRef";

    /// <inheritdoc/>
    public override Elaborator GetElaborator() => new GlobalVariableReferenceElaborator();

    /// <summary>The elaborator for a reference to a global variable: it evaluates the variable.</summary>
    public class GlobalVariableReferenceElaborator : PullElaborator, ISequenceEvaluator
    {
        /// <inheritdoc/>
        public ISequence Evaluate(IXPathContext context) => ((GlobalVariableReference)Expression).EvaluateVariable(context);

        /// <inheritdoc/>
        public override ISequenceEvaluator Eagerly() => this;

        /// <inheritdoc/>
        public override ISequenceEvaluator Lazily(bool repeatable, bool lazyEvaluationRequired) => this;

        /// <inheritdoc/>
        public override PullEvaluator ElaborateForPull()
        {
            var varRef = (GlobalVariableReference)Expression;
            return context => varRef.EvaluateVariable(context).Iterate();
        }

        /// <inheritdoc/>
        public override PushEvaluator ElaborateForPush()
        {
            var varRef = (GlobalVariableReference)Expression;
            return (output, context) =>
            {
                var value = varRef.EvaluateVariable(context).Iterate();
                for (var it = value.Next(); it is not null; it = value.Next())
                {
                    output.Append(it);
                }
                return null;
            };
        }

        /// <inheritdoc/>
        public override ItemEvaluator ElaborateForItem()
        {
            var varRef = (GlobalVariableReference)Expression;
            return context => varRef.EvaluateVariable(context).Head();
        }
    }

    /// <inheritdoc/>
    public override void Export(ExpressionPresenter output)
    {
        output.StartElement("gVarRef", this);
        output.EmitAttribute("name", VariableName);
        output.EmitAttribute("bSlot", BindingSlot);
        output.EndElement();
    }
}
