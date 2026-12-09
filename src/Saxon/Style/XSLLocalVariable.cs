// Ported from net/sf/saxon/style/XSLLocalVariable.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Om;
using Saxon.Value;

namespace Saxon.Style;

/// <summary>A local <c>xsl:variable</c>.</summary>
public class XSLLocalVariable : XSLGeneralVariable
{
    private const SourceBinding.BindingProperty PermittedAttributes =
        SourceBinding.BindingProperty.Select | SourceBinding.BindingProperty.As;

    /// <inheritdoc/>
    public override SourceBinding? GetBindingInformation(StructuredQName name) =>
        name == SourceBinding.VariableQName ? SourceBinding : null;

    /// <inheritdoc/>
    public override bool IsInstruction => true;

    /// <inheritdoc/>
    protected internal override void PrepareAttributes() => SourceBinding.PrepareAttributes(PermittedAttributes);

    /// <summary>The variable's type: declared or inferred.</summary>
    public SequenceType? RequiredType => SourceBinding.GetInferredType(true);

    /// <inheritdoc/>
    public override void FixupReferences()
    {
        SourceBinding.FixupReferences(null);
        base.FixupReferences();
    }

    /// <summary>Compiles the variable's content.</summary>
    /// <param name="exec">The compilation.</param>
    /// <param name="decl">The containing declaration.</param>
    public void CompileLocalVariable(Compilation exec, ComponentDeclaration decl) =>
        SourceBinding.HandleSequenceConstructor(exec, decl);
}
