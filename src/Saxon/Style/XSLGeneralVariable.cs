// Ported from net/sf/saxon/style/XSLGeneralVariable.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Om;

namespace Sagain.Style;

/// <summary>
/// The common part of the elements that bind a variable: <c>xsl:variable</c>, <c>xsl:param</c>
/// and <c>xsl:with-param</c>, global or local.
/// </summary>
internal abstract class XSLGeneralVariable : StyleElement
{
    /// <summary>Makes the element.</summary>
    protected XSLGeneralVariable()
    {
        SourceBinding = new SourceBinding(this);
    }

    /// <summary>The binding the element declares.</summary>
    public SourceBinding SourceBinding { get; }

    /// <summary>The variable's name.</summary>
    public StructuredQName VariableQName => SourceBinding.VariableQName;

    /// <summary>The variable's name, from its binding.</summary>
    public override StructuredQName? ObjectName
    {
        get => SourceBinding.VariableQName;
        set => base.ObjectName = value;
    }

    /// <inheritdoc/>
    protected internal override bool MayContainSequenceConstructor() => true;

    /// <summary>Whether the variable is global (a child of <c>xsl:stylesheet</c>).</summary>
    public bool IsGlobal => IsTopLevel;

    /// <inheritdoc/>
    public override void Validate(ComponentDeclaration? decl) => SourceBinding.Validate();

    /// <inheritdoc/>
    public override void PostValidate() => SourceBinding.PostValidate();
}
