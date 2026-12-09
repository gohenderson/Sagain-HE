// Ported from net/sf/saxon/style/AbsentExtensionElement.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Expr;
using Saxon.Om;
using Saxon.Trans;

namespace Saxon.Style;

/// <summary>
/// An element that the compiler doesn't recognize as an instruction: an extension instruction
/// that isn't available, or an unknown element in the XSLT namespace. It is reported as an
/// error, or its <c>xsl:fallback</c> children are evaluated instead. (Java
/// <c>AbsentExtensionElement</c>.)
/// </summary>
/// <remarks>XSLT 4.0's use of a named template's name as an instruction isn't ported yet.</remarks>
public class AbsentExtensionElement : StyleElement
{
    /// <summary>
    /// Whether the element is an XSLT element the port hasn't got yet (new in the port): it is
    /// reported with <see cref="StyleNodeFactory.NotPortedErrorCode"/>, not as misplaced.
    /// </summary>
    public bool IsNotPorted { get; set; }

    /// <summary>Whether the element is in the XSLT namespace.</summary>
    public override bool IsInXsltNamespace => NodeName!.HasUri(NamespaceUri.Xslt);

    /// <inheritdoc/>
    public override bool IsInstruction => true;

    /// <inheritdoc/>
    protected internal override bool MayContainSequenceConstructor() => true;

    /// <summary>Reports the element's error if it is always reported; then processes the attributes of its children.</summary>
    public override void ProcessAllAttributes()
    {
        if (ReportingCircumstances == OnFailure.IgnoredInstruction)
        {
            return;
        }
        if (ReportingCircumstances == OnFailure.ReportAlways)
        {
            CompileError(ValidationError!);
        }
        if (!(IsTopLevel && ForwardsCompatibleModeIsEnabled()))
        {
            base.ProcessAllAttributes();
        }
    }

    /// <summary>Does nothing: the element's attributes are not checked.</summary>
    protected internal override void PrepareAttributes()
    {
    }

    /// <inheritdoc/>
    protected internal override bool MarkTailCalls() => true;

    /// <inheritdoc/>
    public override void ValidateSubtree(ComponentDeclaration? decl, bool excludeStylesheet)
    {
        if (ReportingCircumstances == OnFailure.IgnoredInstruction || (IsTopLevel && ForwardsCompatibleModeIsEnabled()))
        {
            return;
        }
        base.ValidateSubtree(decl, excludeStylesheet);
    }

    /// <summary>Does nothing.</summary>
    public override void Validate(ComponentDeclaration? decl)
    {
    }

    /// <summary>Compiles to the <c>xsl:fallback</c> children, or to an error raised when evaluated.</summary>
    public override Expression? Compile(Compilation compilation, ComponentDeclaration decl)
    {
        if (IsTopLevel || ReportingCircumstances == OnFailure.IgnoredInstruction)
        {
            return null;
        }
        ValidationError ??= new XmlProcessingIncident("Unknown instruction");
        return FallbackProcessing(compilation, decl, this);
    }
}
