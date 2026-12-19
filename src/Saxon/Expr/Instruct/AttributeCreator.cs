// Ported from net/sf/saxon/expr/instruct/AttributeCreator.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Event;
using Sagain.Lib;
using Sagain.Om;
using Sagain.Str;
using Sagain.Trans;
using Sagain.Tree.Util;
using Sagain.Type;
using Sagain.Type.GNode;
using Sagain.Value;

namespace Sagain.Expr.Instruct;

/// <summary>The base of instructions that construct attribute nodes, with a fixed or a computed name.</summary>
/// <remarks>
/// Schema validation (a type, or strict or lax validation) needs a schema, which Saxon-HE
/// hasn't got; those branches throw <see cref="NotSupportedException"/>.
/// </remarks>
internal abstract class AttributeCreator : SimpleNodeConstructor
{
    private bool _isInstruction;

    /// <summary>Sets whether the constructor counts as an instruction (XSLT's <c>xsl:attribute</c>).</summary>
    /// <param name="inst">Whether it does.</param>
    public void SetInstruction(bool inst) => _isInstruction = inst;

    /// <inheritdoc/>
    public override bool IsInstruction => _isInstruction;

    /// <summary>The type to validate the value against, or null.</summary>
    public ISimpleType? SchemaType { get; set; }

    /// <summary>The validation action (<see cref="Validation"/>).</summary>
    public int ValidationAction { get; set; }

    /// <summary>The options for writing the attribute (<see cref="ReceiverOption"/>).</summary>
    public int Options { get; set; } = ReceiverOption.None;

    /// <summary>Makes the outputter reject a second attribute of the same name.</summary>
    public virtual void SetRejectDuplicates() => Options |= ReceiverOption.RejectDuplicates;

    /// <summary>Notes that the value has no characters that need escaping.</summary>
    public void SetNoSpecialChars() => Options |= ReceiverOption.NoSpecialChars;

    /// <inheritdoc/>
    protected override int ComputeSpecialProperties()
    {
        var p = base.ComputeSpecialProperties();
        if (ValidationAction == Validation.Skip)
        {
            p |= StaticProperty.AllNodesUntyped;
        }
        return p;
    }

    /// <inheritdoc/>
    public override IItemType ItemType => NodeKindType.Attribute;

    /// <inheritdoc/>
    public override void ProcessValue(UnicodeString value, IOutputter output, IXPathContext context)
    {
        if (output is null)
        {
            throw new ArgumentNullException(nameof(output));
        }
        var attName = EvaluateNodeName(context)!;
        var ann = Validate(attName, value, context);
        if (attName.Equals(StandardNames.XmlIdName))
        {
            value = Whitespace.CollapseWhitespace(value);
        }
        try
        {
            output.Attribute(attName, ann, value.ToString(), Location, Options);
        }
        catch (XPathException err) when (StackGuard.PassOn(DynamicError(Location, err, context)))
        {
            throw;
        }
    }

    /// <summary>The type annotation for an attribute's value: <c>xs:untypedAtomic</c> without validation.</summary>
    /// <param name="attName">The attribute's name.</param>
    /// <param name="value">Its value.</param>
    /// <param name="context">The dynamic context.</param>
    protected ISimpleType Validate(INodeName attName, UnicodeString value, IXPathContext context)
    {
        if (SchemaType is not null || ValidationAction == Validation.Strict || ValidationAction == Validation.Lax)
        {
            throw new NotSupportedException("Validating constructed attributes needs a schema (Saxon-EE)");
        }
        return BuiltInAtomicType.UntypedAtomic;
    }

    /// <summary>Validates a parentless attribute made by the instruction.</summary>
    /// <param name="orphan">The attribute.</param>
    /// <param name="context">The dynamic context.</param>
    protected void ValidateOrphanAttribute(Orphan orphan, IXPathContext context)
    {
        if (SchemaType is not null || ValidationAction == Validation.Strict || ValidationAction == Validation.Lax)
        {
            throw new NotSupportedException("Validating constructed attributes needs a schema (Saxon-EE)");
        }
    }
}
