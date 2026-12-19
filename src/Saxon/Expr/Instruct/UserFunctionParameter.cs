// Ported from net/sf/saxon/expr/instruct/UserFunctionParameter.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Om;
using Sagain.Value;

namespace Sagain.Expr.Instruct;

/// <summary>A parameter of a user-defined (or inline) function, which binds a local variable.</summary>
/// <remarks>Not ported: the streamability of XSLT functions, and default values (XPath 4.0).</remarks>
internal class UserFunctionParameter : ILocalBinding
{
    private SequenceType? _requiredType;
    private StructuredQName? _variableQName;

    /// <inheritdoc/>
    public bool IsGlobal => false;

    /// <inheritdoc/>
    public bool IsAssignable => false;

    /// <summary>Whether an argument must be supplied (always, before XPath 4.0).</summary>
    public bool IsRequired { get; set; } = true;

    /// <summary>The slot that holds the parameter's value in the function's stack frame.</summary>
    public int SlotNumber { get; set; }

    /// <inheritdoc/>
    public int LocalSlotNumber => SlotNumber;

    /// <inheritdoc/>
    public SequenceType RequiredType
    {
        get => _requiredType ?? SequenceType.AnySequence;
        set => _requiredType = value;
    }

    /// <inheritdoc/>
    public StructuredQName VariableQName
    {
        get => _variableQName ?? throw new InvalidOperationException("The parameter has no name");
        set => _variableQName = value;
    }

    /// <inheritdoc/>
    public void AddReference(VariableReference reference, bool isLoopingReference)
    {
    }

    /// <summary>The number of references (the Java always says 999).</summary>
    public static int ReferenceCount => 999;

    /// <inheritdoc/>
    public void SetIndexedVariable() => IsIndexedVariable = true;

    /// <inheritdoc/>
    public bool IsIndexedVariable { get; private set; }

    /// <inheritdoc/>
    public ISequence EvaluateVariable(IXPathContext context) =>
        (context ?? throw new ArgumentNullException(nameof(context))).EvaluateLocalVariable(SlotNumber)!;
}
