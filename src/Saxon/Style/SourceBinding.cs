// Ported from net/sf/saxon/style/SourceBinding.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Expr.Instruct;
using Sagain.Expr.Parser;
using Sagain.Om;
using Sagain.Str;
using Sagain.Trans;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Style;

/// <summary>
/// What a variable or parameter declaration in a stylesheet says (its name, type, value and
/// properties), and the references to it found while compiling. (Java <c>SourceBinding</c>.)
/// </summary>
/// <remarks>XSLT 4.0's <c>xsl:sequence</c> and the like that stop a variable's content making a
/// document node (<c>AutoDocumentInhibitor</c>) aren't ported yet.</remarks>
internal class SourceBinding
{
    private StructuredQName? _name;
    private SequenceType? _declaredType;
    private SequenceType? _inferredType;
    private Visibility _visibility;
    private IGroundedValue? _constantValue;
    private BindingProperty _properties;

    /// <summary>The properties of a binding. (Java <c>BindingProperty</c>, an <c>EnumSet</c> here a set of flags.)</summary>
    [Flags]
    public enum BindingProperty
    {
        /// <summary>No properties.</summary>
        None = 0,

        /// <summary>Private.</summary>
        Private = 1,

        /// <summary>A global variable or parameter.</summary>
        Global = 2,

        /// <summary>A parameter.</summary>
        Param = 4,

        /// <summary>A tunnel parameter.</summary>
        Tunnel = 8,

        /// <summary>A required parameter.</summary>
        Required = 16,

        /// <summary>A parameter required because its type doesn't allow the empty sequence.</summary>
        ImplicitlyRequired = 32,

        /// <summary>Assignable (<c>saxon:assignable</c>).</summary>
        Assignable = 64,

        /// <summary>Allows a <c>select</c> attribute.</summary>
        Select = 128,

        /// <summary>Allows an <c>as</c> attribute.</summary>
        As = 256,

        /// <summary>Must have no content.</summary>
        DisallowsContent = 512,

        /// <summary>Static.</summary>
        Static = 1024,

        /// <summary>Allows a <c>visibility</c> attribute.</summary>
        Visibility = 2048,

        /// <summary>Implicitly declared.</summary>
        ImplicitlyDeclared = 4096,
    }

    /// <summary>The binding of a declaration element.</summary>
    public SourceBinding(StyleElement sourceElement)
    {
        SourceElement = sourceElement;
    }

    /// <summary>The slot manager, for a global variable's declaration.</summary>
    protected internal SlotManager? SlotManager { get; set; }

    /// <summary>The references found to the variable.</summary>
    public List<IBindingReference> References { get; } = new(10);

    /// <summary>Reads the declaration's attributes; the permitted properties say which are allowed.</summary>
    public void PrepareAttributes(BindingProperty permittedAttributes)
    {
        AttributeInfo? selectAtt = null;
        string? asAtt = null;
        string? extraAsAtt = null;
        string? requiredAtt = null;
        string? tunnelAtt = null;
        string? assignableAtt = null;
        string? staticAtt = null;
        string? visibilityAtt = null;
        foreach (var att in SourceElement.Attributes())
        {
            var attName = att.NodeName;
            var f = attName.DisplayName;
            if (f == "name")
            {
                if (_name is null || _name.Equals(ErrorName()))
                {
                    ProcessVariableName(att.Value);
                }
            }
            else if (f == "select")
            {
                if ((permittedAttributes & BindingProperty.Select) != 0)
                {
                    selectAtt = att;
                }
                else
                {
                    SourceElement.CompileErrorInAttribute(
                        "The select attribute is not permitted on a function parameter", "XTSE0760", "select");
                }
            }
            else if (f == "as" && (permittedAttributes & BindingProperty.As) != 0)
            {
                asAtt = att.Value;
            }
            else if (f == "required" && (permittedAttributes & BindingProperty.Required) != 0)
            {
                requiredAtt = Whitespace.Trim(att.Value);
            }
            else if (f == "tunnel")
            {
                tunnelAtt = Whitespace.Trim(att.Value);
            }
            else if (f == "static" && (permittedAttributes & BindingProperty.Static) != 0)
            {
                staticAtt = Whitespace.Trim(att.Value);
            }
            else if (f == "visibility" && (permittedAttributes & BindingProperty.Visibility) != 0)
            {
                visibilityAtt = Whitespace.Trim(att.Value);
            }
            else if (attName.NamespaceUri == NamespaceUri.Saxon)
            {
                if (SourceElement.IsExtensionAttributeAllowed(attName.DisplayName))
                {
                    if (attName.LocalPart == "assignable" && (permittedAttributes & BindingProperty.Assignable) != 0)
                    {
                        assignableAtt = Whitespace.Trim(att.Value);
                    }
                    else if (attName.LocalPart == "as")
                    {
                        extraAsAtt = att.Value;
                    }
                    else
                    {
                        SourceElement.CheckUnknownAttribute(att.NodeName);
                    }
                }
            }
            else
            {
                SourceElement.CheckUnknownAttribute(att.NodeName);
            }
        }
        if (_name is null)
        {
            SourceElement.ReportAbsence("name");
            _name = ErrorName();
        }
        if (selectAtt is not null)
        {
            SelectExpression = SourceElement.MakeExpression(selectAtt.Value, selectAtt);
        }
        if (requiredAtt is not null)
        {
            var required = SourceElement.ProcessBooleanAttribute("required", requiredAtt);
            SetProperty(BindingProperty.Required, required);
            if (required && SelectExpression is not null)
            {
                SourceElement.CompileError("xsl:param: cannot supply a default value when required='yes'");
            }
        }
        if (tunnelAtt is not null)
        {
            var tunnel = SourceElement.ProcessBooleanAttribute("tunnel", tunnelAtt);
            if (tunnel && (permittedAttributes & BindingProperty.Tunnel) == 0)
            {
                SourceElement.CompileErrorInAttribute("The only permitted value of the 'tunnel' attribute is 'no'", "XTSE0020", "tunnel");
            }
            SetProperty(BindingProperty.Tunnel, tunnel);
        }
        if (assignableAtt is not null)
        {
            SetProperty(BindingProperty.Assignable, SourceElement.ProcessBooleanAttribute("saxon:assignable", assignableAtt));
        }
        if (staticAtt is not null)
        {
            var statick = SourceElement.ProcessBooleanAttribute("static", staticAtt);
            SetProperty(BindingProperty.Static, statick);
            if (statick)
            {
                SetProperty(BindingProperty.DisallowsContent, true);
            }
            if (statick && !HasProperty(BindingProperty.Global))
            {
                SourceElement.CompileErrorInAttribute("Only global declarations can be static", "XTSE0020", "static");
            }
        }
        _declaredType = CombineTypeDeclarations(asAtt, extraAsAtt);
        if (visibilityAtt is not null)
        {
            if (HasProperty(BindingProperty.Param))
            {
                SourceElement.CompileErrorInAttribute("The visibility attribute is not allowed on xsl:param", "XTSE0020", "visibility");
            }
            else
            {
                _visibility = SourceElement.InterpretVisibilityValue(visibilityAtt, "");
            }
            if (!HasProperty(BindingProperty.Global))
            {
                SourceElement.CompileErrorInAttribute("The visibility attribute is allowed only on global declarations", "XTSE0020", "visibility");
            }
        }
        if (HasProperty(BindingProperty.Static) && _visibility != Visibility.Private && visibilityAtt is not null)
        {
            SourceElement.CompileErrorInAttribute("A static variable or parameter must be private", "XTSE0020", "static");
        }
    }

    /// <summary>Reads the attributes of a template's parameter that make up the template's signature.</summary>
    public void PrepareTemplateSignatureAttributes()
    {
        string? asAtt = null;
        string? extraAsAtt = null;
        foreach (var att in SourceElement.Attributes())
        {
            var attName = att.NodeName;
            var f = attName.DisplayName;
            if (f == "name")
            {
                if (_name is null || _name.Equals(ErrorName()))
                {
                    ProcessVariableName(att.Value);
                }
            }
            else if (f == "as")
            {
                asAtt = att.Value;
            }
            else if (f == "required")
            {
                SetProperty(BindingProperty.Required, SourceElement.ProcessBooleanAttribute("required", Whitespace.Trim(att.Value)));
            }
            else if (f == "tunnel")
            {
                SetProperty(BindingProperty.Tunnel, SourceElement.ProcessBooleanAttribute("tunnel", Whitespace.Trim(att.Value)));
            }
            else if (attName.NamespaceUri == NamespaceUri.Saxon && attName.LocalPart == "as")
            {
                SourceElement.CompileWarning("saxon:as is deprecated", SaxonErrorCode.SXWN9053);
                extraAsAtt = att.Value;
            }
        }
        if (_name is null)
        {
            SourceElement.ReportAbsence("name");
            _name = ErrorName();
        }
        _declaredType = CombineTypeDeclarations(asAtt, extraAsAtt);
    }

    private SequenceType? CombineTypeDeclarations(string? asAtt, string? extraAsAtt)
    {
        SequenceType? declaredType = null;
        if (asAtt is not null)
        {
            try
            {
                declaredType = SourceElement.MakeSequenceType(asAtt);
            }
            catch (XPathException e)
            {
                SourceElement.CompileErrorInAttribute(e.Message, e.ShowErrorCode(), "as");
            }
        }
        if (extraAsAtt is not null)
        {
            SequenceType extraResultType;
            try
            {
                extraResultType = SourceElement.MakeExtendedSequenceType(extraAsAtt);
            }
            catch (XPathException e)
            {
                SourceElement.CompileErrorInAttribute(e.Message, e.ShowErrorCode(), "saxon:as");
                extraResultType = SequenceType.AnySequence;
            }
            if (asAtt is not null)
            {
                var rel = Subsumption.SequenceTypeRelationship(extraResultType, declaredType!);
                if (rel is Affinity.SameType or Affinity.SubsumedBy)
                {
                    declaredType = extraResultType;
                }
                else
                {
                    SourceElement.CompileErrorInAttribute("When both are present, @saxon:as must be a subtype of @as", "SXER7TBA", "as");
                }
            }
            else
            {
                declaredType = extraResultType;
            }
        }
        return declaredType;
    }

    /// <summary>The declaration element.</summary>
    public StyleElement SourceElement { get; }

    /// <summary>Sets the variable's name.</summary>
    public void SetVariableQName(StructuredQName name) => _name = name;

    /// <summary>Sets the variable's declared type.</summary>
    public void SetDeclaredType(SequenceType declaredType) => _declaredType = declaredType;

    private void ProcessVariableName(string? nameAttribute)
    {
        if (nameAttribute is not null)
        {
            if (nameAttribute.StartsWith("$", StringComparison.Ordinal))
            {
                SourceElement.CompileErrorInAttribute("Invalid variable name (no '$' sign needed)", "XTSE0020", "name");
                nameAttribute = nameAttribute.Substring(1);
            }
            _name = SourceElement.MakeQName(nameAttribute, null, "name");
        }
    }

    private static StructuredQName ErrorName() => new("saxon", NamespaceUri.Saxon, "error-variable-name");

    /// <summary>Checks the declaration's content against its attributes.</summary>
    /// <exception cref="XPathException">A static error.</exception>
    public void Validate()
    {
        if (SelectExpression is not null && SourceElement.HasChildNodes)
        {
            SourceElement.CompileError("An " + SourceElement.DisplayName + " element with a select attribute must be empty", "XTSE0620");
        }
        if (HasProperty(BindingProperty.DisallowsContent) && SourceElement.HasChildNodes)
        {
            if (IsStatic)
            {
                SourceElement.CompileError("A static variable or parameter must have no content", "XTSE0010");
            }
            else
            {
                SourceElement.CompileError("Within xsl:function, an xsl:param element must have no content", "XTSE0620");
            }
        }
        if (_visibility == Visibility.Abstract && (SelectExpression is not null || SourceElement.HasChildNodes))
        {
            SourceElement.CompileError("An abstract variable must have no select attribute and no content", "XTSE0620");
        }
    }

    /// <summary>
    /// Completes the checking once the children have been checked: works out the implicit
    /// value of a declaration with no <c>select</c> and no content, and type-checks the value.
    /// </summary>
    /// <exception cref="XPathException">A static error.</exception>
    public void PostValidate()
    {
        CheckAgainstRequiredType(_declaredType);
        if (SelectExpression is null && !HasProperty(BindingProperty.DisallowsContent) && _visibility != Visibility.Abstract)
        {
            if (!SourceElement.HasChildNodes)
            {
                if (_declaredType is null)
                {
                    SelectExpression = new StringLiteral(StringValue.EmptyString);
                    SelectExpression.SetRetainedStaticContext(SourceElement.MakeRetainedStaticContext());
                }
                else if (SourceElement is XSLLocalParam or XSLGlobalParam)
                {
                    if (!HasProperty(BindingProperty.Required))
                    {
                        if (Cardinality.AllowsZero(_declaredType.Cardinality))
                        {
                            SelectExpression = Literal.MakeEmptySequence();
                            SelectExpression.SetRetainedStaticContext(SourceElement.MakeRetainedStaticContext());
                        }
                        else
                        {
                            SetProperty(BindingProperty.ImplicitlyRequired, true);
                        }
                    }
                }
                else if (Cardinality.AllowsZero(_declaredType.Cardinality))
                {
                    SelectExpression = Literal.MakeEmptySequence();
                    SelectExpression.SetRetainedStaticContext(SourceElement.MakeRetainedStaticContext());
                }
                else
                {
                    SourceElement.CompileError("The implicit value () is not valid for the declared type", "XTTE0570");
                }
            }
        }
        SelectExpression = SourceElement.TypeCheck("select", SelectExpression);
    }

    /// <summary>Whether the variable is static.</summary>
    public bool IsStatic => HasProperty(BindingProperty.Static);

    /// <summary>Checks the <c>select</c> expression against a required type, adding conversions if needed.</summary>
    public void CheckAgainstRequiredType(SequenceType? required)
    {
        if (_visibility == Visibility.Abstract)
        {
            return;
        }
        try
        {
            if (required is not null && SelectExpression is not null)
            {
                var category = RoleDiagnostic.Variable;
                var errorCode = "XTTE0570";
                if (SourceElement is XSLLocalParam)
                {
                    category = RoleDiagnostic.Param;
                    errorCode = "XTTE0600";
                }
                else if (SourceElement is XSLWithParam or XSLGlobalParam)
                {
                    category = RoleDiagnostic.Param;
                    errorCode = "XTTE0590";
                }
                var name = _name!.DisplayName;
                SelectExpression = SourceElement.Configuration.GetTypeChecker(false).StaticTypeCheck(
                    SelectExpression, required, () => new RoleDiagnostic(category, name, 0, errorCode),
                    SourceElement.MakeExpressionVisitor());
            }
        }
        catch (XPathException err)
        {
            err.SetLocation(SourceElement);
            SourceElement.CompileError(err);
            SelectExpression = new ErrorExpression(err);
        }
    }

    /// <summary>The variable's name.</summary>
    public StructuredQName VariableQName
    {
        get
        {
            if (_name is null)
            {
                ProcessVariableName(SourceElement.GetAttributeValue(NamespaceUri.Null, "name"));
            }
            return _name!;
        }
    }

    /// <summary>Sets or clears a property.</summary>
    public void SetProperty(BindingProperty prop, bool flag)
    {
        if (flag)
        {
            _properties |= prop;
        }
        else
        {
            _properties &= ~prop;
        }
    }

    /// <summary>Whether the binding has a property.</summary>
    public bool HasProperty(BindingProperty prop) => (_properties & prop) != 0;

    /// <summary>
    /// Compiles the declaration's content as its value: a document node holding it, if there
    /// is no <c>as</c> attribute, or the sequence it makes, checked against the type.
    /// </summary>
    /// <exception cref="XPathException">A static error.</exception>
    public void HandleSequenceConstructor(Compilation compilation, ComponentDeclaration decl)
    {
        if (!SourceElement.HasChildNodes)
        {
            return;
        }
        if (_declaredType is null)
        {
            var b = SourceElement.CompileSequenceConstructor(compilation, decl, true);
            var textonly = UType.Text.Subsumes(b.ItemType.UType);
            UnicodeString? constant = null;
            if (textonly && b is ValueOf vo && vo.Select is StringLiteral sl)
            {
                constant = sl.UnicodeString;
            }
            var doc = new DocumentInstr(textonly, constant) { ContentExpression = b };
            doc.SetRetainedStaticContext(SourceElement.MakeRetainedStaticContext());
            SelectExpression = doc;
        }
        else
        {
            SelectExpression = SourceElement.CompileSequenceConstructor(compilation, decl, true);
            try
            {
                var name = _name!.DisplayName;
                SelectExpression = SelectExpression.Simplify();
                SelectExpression = SourceElement.Configuration.GetTypeChecker(false).StaticTypeCheck(
                    SelectExpression, _declaredType, () => new RoleDiagnostic(RoleDiagnostic.Variable, name, 0, "XTTE0570"),
                    SourceElement.MakeExpressionVisitor());
            }
            catch (XPathException err)
            {
                err.SetLocation(SourceElement);
                var error = new XmlProcessingException(err);
                SourceElement.CompileError(error);
                SelectExpression = new ErrorExpression(error);
            }
        }
    }

    /// <summary>The declared type (from the <c>as</c> attribute), or null.</summary>
    public SequenceType? DeclaredType
    {
        get
        {
            if (_declaredType is null)
            {
                var asAtt = SourceElement.GetAttributeValue(NamespaceUri.Null, "as");
                if (asAtt is null)
                {
                    return null;
                }
                try
                {
                    _declaredType = SourceElement.MakeSequenceType(asAtt);
                }
                catch (XPathException)
                {
                    // the error is reported when the attribute is processed
                }
            }
            return _declaredType;
        }
    }

    /// <summary>The expression giving the variable's value, or null.</summary>
    public Expression? SelectExpression { get; private set; }

    /// <summary>
    /// The type of the variable's value: the declared type for a parameter, an assignable or a
    /// public variable; otherwise what the value is known to be.
    /// </summary>
    /// <param name="useContentRules">Whether to infer the type of a declaration with content.</param>
    public SequenceType? GetInferredType(bool useContentRules)
    {
        if (_inferredType is not null)
        {
            return _inferredType;
        }
        var visibility = SourceElement.Visibility;
        if (HasProperty(BindingProperty.Param) || HasProperty(BindingProperty.Assignable) ||
            !(visibility is Visibility.Private or Visibility.Final))
        {
            return _inferredType = DeclaredType ?? SequenceType.AnySequence;
        }
        if (SelectExpression is not null)
        {
            var th = SourceElement.Configuration.TypeHierarchy;
            if (Literal.IsEmptySequence(SelectExpression))
            {
                return _inferredType = _declaredType ?? SequenceType.AnySequence;
            }
            var actual = SelectExpression.ItemType;
            var card = SelectExpression.Cardinality;
            if (_declaredType is not null)
            {
                if (!th.IsSubType(actual, _declaredType.PrimaryType))
                {
                    actual = _declaredType.PrimaryType;
                }
                if (!Cardinality.Subsumes(_declaredType.Cardinality, card))
                {
                    card = _declaredType.Cardinality;
                }
            }
            return _inferredType = SequenceType.MakeSequenceType(actual, card);
        }
        if (useContentRules)
        {
            if (SourceElement.HasChildNodes)
            {
                return _declaredType ?? SequenceType.MakeSequenceType(Type.GNode.NodeKindType.Document, StaticProperty.ExactlyOne);
            }
            return _declaredType ?? SequenceType.SingleString;
        }
        return _declaredType;
    }

    /// <summary>Records a reference to the variable, to be fixed up once the variable is compiled.</summary>
    public void RegisterReference(IBindingReference reference) => References.Add(reference);

    /// <summary>The variable's value, if it is a constant known at compile time; otherwise null.</summary>
    public IGroundedValue? ConstantValue
    {
        get
        {
            if (_constantValue is null)
            {
                var type = GetInferredType(true)!;
                var th = SourceElement.Configuration.TypeHierarchy;
                if (!HasProperty(BindingProperty.Assignable) && !HasProperty(BindingProperty.Param) &&
                    !(_visibility is Visibility.Public or Visibility.Abstract) &&
                    SelectExpression is Literal literal)
                {
                    var relation = th.Relationship(SelectExpression.ItemType, type.PrimaryType);
                    if (relation is Affinity.SameType or Affinity.SubsumedBy)
                    {
                        _constantValue = literal.GroundedValue;
                    }
                }
            }
            return _constantValue;
        }
    }

    /// <summary>Fixes up the references to a global variable, giving them its compiled form and static type.</summary>
    public void FixupReferences(GlobalVariable? compiledGlobalVariable)
    {
        var type = GetInferredType(true);
        var properties = 0;
        if (!HasProperty(BindingProperty.Assignable) && !HasProperty(BindingProperty.Param) &&
            !(_visibility is Visibility.Public or Visibility.Abstract) && SelectExpression is not null)
        {
            properties = SelectExpression.SpecialProperties;
        }
        foreach (var reference in References)
        {
            if (compiledGlobalVariable is not null)
            {
                reference.Fixup(compiledGlobalVariable);
            }
            reference.SetStaticType(type, ConstantValue, properties);
        }
    }

    /// <summary>Fixes up the references to a local variable, binding them to its compiled form.</summary>
    protected internal void FixupBinding(IBinding binding)
    {
        foreach (var reference in References)
        {
            reference.Fixup(binding);
        }
    }
}
