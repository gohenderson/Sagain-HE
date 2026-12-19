// Ported from net/sf/saxon/style/XSLAttributeSet.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.


using Sagain.Expr;
using Sagain.Expr.Instruct;
using Sagain.Om;
using Sagain.Trans;
using Sagain.Type.GNode;
using Sagain.Value;

namespace Sagain.Style;

/// <summary>An <c>xsl:attribute-set</c> declaration in the stylesheet.</summary>
internal sealed class XSLAttributeSet : StyleElement, IStylesheetComponent
{
    private string? _nameAtt;
    private string? _useAtt;
    private string? _visibilityAtt;
    private SlotManager? _stackFrameMap;
    private readonly List<ComponentDeclaration> _attributeSetElements = [];
    private StructuredQName[]? _useAttributeSetNames;
    private readonly List<Expression> _containedInstructions = [];
    private bool _validated;
    private Visibility _visibility;
    private bool _streamable;

    /// <inheritdoc/>
    public Actor? Actor =>
        PrincipalStylesheetModule.StylesheetPackage.GetComponent(
            new SymbolicName(StandardNames.XslAttributeSet, ObjectName!))!.Actor;

    /// <inheritdoc/>
    public SymbolicName? SymbolicName => new(StandardNames.XslAttributeSet, ObjectName!);

    /// <inheritdoc/>
    public void CheckCompatibility(Component component)
    {
        if (component is null)
        {
            throw new ArgumentNullException(nameof(component));
        }
        if (((AttributeSet)component.Actor).IsDeclaredStreamable && !IsDeclaredStreamable)
        {
            CompileError("The overridden attribute set is declared streamable, " +
                         "so the overriding attribute set must also be declared streamable");
        }
    }

    /// <inheritdoc/>
    public override bool IsDeclaration => true;

    /// <summary>The name of the attribute set.</summary>
    public StructuredQName AttributeSetName => ObjectName!;

    /// <summary>Whether the attribute set is declared streamable.</summary>
    public bool IsDeclaredStreamable => _streamable;

    /// <inheritdoc/>
    protected internal override void PrepareAttributes()
    {
        _useAtt = null;
        string? streamableAtt = null;
        foreach (var att in Attributes())
        {
            var attName = att.NodeName;
            var value = att.Value;
            switch (attName.DisplayName)
            {
                case "name":
                    _nameAtt = Whitespace.Trim(value);
                    break;
                case "use-attribute-sets":
                    _useAtt = value;
                    break;
                case "streamable":
                    streamableAtt = value;
                    break;
                case "visibility":
                    _visibilityAtt = Whitespace.Trim(value);
                    break;
                default:
                    CheckUnknownAttribute(attName);
                    break;
            }
        }
        if (_nameAtt is null)
        {
            ReportAbsence("name");
            ObjectName = new StructuredQName("", NamespaceUri.Null, "attribute-set-error-name");
            return;
        }
        _visibility = _visibilityAtt is null ? Visibility.Private : InterpretVisibilityValue(_visibilityAtt, "");
        if (streamableAtt is not null)
        {
            _streamable = ProcessStreamableAtt(streamableAtt);
        }
        ObjectName = MakeQName(_nameAtt, null, "name");
    }

    /// <inheritdoc/>
    public override StructuredQName? ObjectName
    {
        get
        {
            var o = base.ObjectName;
            if (o is null)
            {
                PrepareAttributes();
                o = base.ObjectName;
            }
            return o;
        }
        set => base.ObjectName = value;
    }

    /// <inheritdoc/>
    public override void Validate(ComponentDeclaration? decl)
    {
        if (_validated)
        {
            return;
        }
        CheckTopLevel("XTSE0010", true);
        _stackFrameMap = new SlotManager();
        foreach (var child in Children())
        {
            if (child is XSLAttribute)
            {
                if (_visibility == Visibility.Abstract)
                {
                    CompileError("An abstract attribute-set must contain no xsl:attribute instructions");
                }
            }
            else
            {
                CompileError("Only xsl:attribute is allowed within xsl:attribute-set", "XTSE0010");
            }
        }
        if (_useAtt is not null)
        {
            if (_visibility == Visibility.Abstract)
            {
                CompileError("An abstract attribute-set must have no @use-attribute-sets attribute");
            }
            // identify any attribute sets that this one refers to
            _useAttributeSetNames = GetUsedAttributeSets(_useAtt);
        }
        _validated = true;
    }

    /// <summary>The names of the attribute sets this one uses, or null.</summary>
    public IReadOnlyList<StructuredQName>? UseAttributeSetNames => _useAttributeSetNames;

    /// <inheritdoc/>
    public override void Index(ComponentDeclaration decl, PrincipalStylesheetModule top)
    {
        if (top is null)
        {
            throw new ArgumentNullException(nameof(top));
        }
        top.IndexAttributeSet(decl);
    }

    /// <summary>Checks for circular references to attribute sets.</summary>
    /// <param name="origin">The attribute set the check started from.</param>
    /// <exception cref="XPathException">XTSE0720, if the definition is circular.</exception>
    public void CheckCircularity(XSLAttributeSet origin)
    {
        if (this == origin)
        {
            CompileError("The definition of the attribute set is circular", "XTSE0720");
        }
        else
        {
            if (!_validated)
            {
                // if this attribute set isn't validated yet, we don't check it.
                // The circularity will be detected when the last attribute set in the cycle
                // gets validated
                return;
            }
            foreach (var attributeSetElement in _attributeSetElements)
            {
                var element = (XSLAttributeSet)attributeSetElement.SourceElement;
                element.CheckCircularity(origin);
                if (_streamable && !element._streamable)
                {
                    CompileError("Attribute-set is declared streamable but references a non-streamable attribute set " +
                                 element.AttributeSetName.DisplayName, "XTSE3430");
                }
            }
        }
    }

    /// <summary>The compiled instructions of this declaration.</summary>
    public IList<Expression> ContainedInstructions => _containedInstructions;

    /// <inheritdoc/>
    public SlotManager? SlotManager => _stackFrameMap;

    /// <inheritdoc/>
    public override void CompileDeclaration(Compilation compilation, ComponentDeclaration decl)
    {
        if (IsActionCompleted(ActionCompile))
        {
            return;
        }
        if (_useAtt is not null)
        {
            // identify any attribute sets that this one refers to
            var invocations = UseAttributeSet.MakeUseAttributeSetInstructions(_useAttributeSetNames!, this);
            if (invocations.Count > 0)
            {
                _containedInstructions.Add(UseAttributeSet.MakeCompositeExpression(invocations));
            }

            // check for circularity
            foreach (var name in _useAttributeSetNames!)
            {
                PrincipalStylesheetModule.GetAttributeSets(name, _attributeSetElements);
            }
            foreach (var attributeSetElement in _attributeSetElements)
            {
                ((XSLAttributeSet)attributeSetElement.SourceElement).CheckCircularity(this);
            }

            if (_streamable)
            {
                foreach (var attributeSetElement in _attributeSetElements)
                {
                    if (!((XSLAttributeSet)attributeSetElement.SourceElement)._streamable)
                    {
                        CompileError("Attribute set is declared streamable, " +
                                     "but references an attribute set that is not declared streamable", "XTSE0730");
                    }
                }
            }
        }

        foreach (var childNode in Children())
        {
            if (childNode is not XSLAttribute node)
            {
                continue;
            }
            var inst = node.Compile(compilation, decl)!;
            inst.SetRetainedStaticContext(MakeRetainedStaticContext());
            inst = inst.Simplify();
            SetInstructionLocation(this, inst);
            _containedInstructions.Add(inst);
        }
        SetActionCompleted(ActionCompile);
    }

    /// <inheritdoc/>
    public void Optimize(ComponentDeclaration declaration)
    {
        // Already done earlier
    }
}
