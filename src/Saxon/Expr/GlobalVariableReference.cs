// Ported from net/sf/saxon/expr/GlobalVariableReference.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Expr.Elab;
using Saxon.Expr.Instruct;
using Saxon.Expr.Parser;
using Saxon.Om;
using Saxon.Trans;

namespace Saxon.Expr;

/// <summary>A reference to a global variable.</summary>
/// <remarks>
/// XSLT's binding slots and target components (by which a reference is redirected to an
/// overriding variable) come with XSLT; a reference here always evaluates its own variable, as
/// the Java does for XQuery and for private and final variables. Not ported: <c>export</c>
/// (SEF files) and the push evaluator of its elaborator.
/// </remarks>
public class GlobalVariableReference : VariableReference
{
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
    public override ISequence EvaluateVariable(IXPathContext c) =>
        ((GlobalVariable)Binding!).EvaluateVariable(c);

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
        public override ItemEvaluator ElaborateForItem()
        {
            var varRef = (GlobalVariableReference)Expression;
            return context => varRef.EvaluateVariable(context).Head();
        }
    }
}
