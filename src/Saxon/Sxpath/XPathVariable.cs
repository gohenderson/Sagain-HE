// Ported from net/sf/saxon/sxpath/XPathVariable.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Expr;
using Saxon.Om;
using Saxon.Value;

namespace Saxon.Sxpath;

/// <summary>
/// An external variable of a free-standing XPath expression, declared through
/// <see cref="IndependentContext.DeclareVariable(StructuredQName)"/>. Its value is set in the
/// <see cref="XPathDynamicContext"/>.
/// </summary>
public sealed class XPathVariable : ILocalBinding
{
    private XPathVariable(StructuredQName name)
    {
        VariableQName = name;
    }

    /// <summary>Makes a variable.</summary>
    /// <param name="name">The variable's name.</param>
    /// <returns>The variable.</returns>
    public static XPathVariable Make(StructuredQName name) => new(name ?? throw new ArgumentNullException(nameof(name)));

    /// <inheritdoc/>
    public bool IsGlobal => false;

    /// <inheritdoc/>
    public bool IsAssignable => false;

    /// <inheritdoc/>
    public SequenceType RequiredType { get; set; } = SequenceType.AnySequence;

    /// <summary>The variable's slot in the stack frame.</summary>
    public int SlotNumber { get; set; }

    /// <inheritdoc/>
    public int LocalSlotNumber => SlotNumber;

    /// <inheritdoc/>
    public StructuredQName VariableQName { get; }

    /// <inheritdoc/>
    public void AddReference(VariableReference reference, bool isLoopingReference)
    {
    }

    /// <summary>A default value, or null.</summary>
    public ISequence? DefaultValue { get; set; }

    /// <inheritdoc/>
    public ISequence EvaluateVariable(IXPathContext context) =>
        (context ?? throw new ArgumentNullException(nameof(context))).EvaluateLocalVariable(SlotNumber)!;

    /// <inheritdoc/>
    public void SetIndexedVariable()
    {
    }

    /// <inheritdoc/>
    public bool IsIndexedVariable => false;
}
